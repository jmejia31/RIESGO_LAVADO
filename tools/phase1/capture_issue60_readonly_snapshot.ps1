param(
  [Parameter(Mandatory=$true)][string]$OutputDirectory,
  [string]$OracleAssembly
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$schema='RIESGO_LAVADO'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if([string]::IsNullOrWhiteSpace($OracleAssembly)){$OracleAssembly=Join-Path $root 'backend\RL.API\bin\Debug\net8.0\Oracle.ManagedDataAccess.dll'}
$utc=[DateTime]::UtcNow.ToString('o',[Globalization.CultureInfo]::InvariantCulture)
if(-not (Test-Path -LiteralPath $OracleAssembly)){throw 'ODP_NET_ASSEMBLY_NOT_FOUND'}
Add-Type -Path (Resolve-Path -LiteralPath $OracleAssembly)
$secretLines=@(dotnet user-secrets list --project (Join-Path $root 'backend\RL.API') 2>$null)
$secrets=@{}
foreach($line in $secretLines){if($line -match '^([^=]+)\s*=\s*(.*)$'){$secrets[$Matches[1].Trim()]=$Matches[2].Trim()}}
if($secrets['Database:Profile'] -ne 'PRODUCTION'){throw 'EXPECTED_PRODUCTION_PROFILE_NOT_CONFIGURED'}
$connectionString=$secrets['ConnectionStrings:OracleDB_Production']
if([string]::IsNullOrWhiteSpace($connectionString)){throw 'READONLY_ORACLE_CONNECTION_NOT_CONFIGURED'}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$stamp=Get-Date -Format 'yyyyMMdd_HHmmss'
$dataFile=Join-Path $OutputDirectory "oracle-matrices-readonly-current-$stamp.json"
$manifestFile="$dataFile.manifest.json"
$cn=[Oracle.ManagedDataAccess.Client.OracleConnection]::new($connectionString)
function Invoke-Query([string]$Sql){
  $cmd=$cn.CreateCommand();$cmd.CommandTimeout=300;$cmd.CommandText=$Sql
  $reader=$cmd.ExecuteReader();$rows=[Collections.Generic.List[object]]::new()
  while($reader.Read()){$row=[ordered]@{};for($i=0;$i -lt $reader.FieldCount;$i++){$v=$null;if(-not $reader.IsDBNull($i)){$v=$reader.GetValue($i);if($v -is [Oracle.ManagedDataAccess.Types.OracleClob]){$v=$v.Value}elseif($v -is [Oracle.ManagedDataAccess.Types.OracleBlob]){$v=[Convert]::ToBase64String($v.Value)}elseif($v -is [Oracle.ManagedDataAccess.Types.OracleDecimal]){$v=$v.Value.ToString('G29',[Globalization.CultureInfo]::InvariantCulture)}elseif($v -is [decimal]){$v=$v.ToString('G29',[Globalization.CultureInfo]::InvariantCulture)}elseif($v -is [Oracle.ManagedDataAccess.Types.OracleDate] -or $v -is [Oracle.ManagedDataAccess.Types.OracleTimeStamp] -or $v -is [Oracle.ManagedDataAccess.Types.OracleTimeStampTZ] -or $v -is [Oracle.ManagedDataAccess.Types.OracleTimeStampLTZ]){$v=$v.Value.ToString('o',[Globalization.CultureInfo]::InvariantCulture)}elseif($v -is [Oracle.ManagedDataAccess.Types.OracleString]){$v=$v.Value}elseif($v -is [Oracle.ManagedDataAccess.Types.OracleBinary]){$v=[Convert]::ToBase64String($v.Value)}elseif($v -is [DateTime]){$v=$v.ToString('o',[Globalization.CultureInfo]::InvariantCulture)}elseif($v -is [byte[]]){$v=[Convert]::ToBase64String($v)}};$row[$reader.GetName($i)]=$v};$rows.Add([pscustomobject]$row)}
  $reader.Close();$cmd.Dispose();return $rows.ToArray()
}
function Read-Ddl([string]$Kind,[string]$Name){$cmd=$cn.CreateCommand();$cmd.CommandTimeout=300;$cmd.BindByName=$true;$cmd.CommandText='select dbms_metadata.get_ddl(:kind,:name,user) from dual';$pk=$cmd.Parameters.Add('kind',[Oracle.ManagedDataAccess.Client.OracleDbType]::Varchar2,30);$pk.Value=$Kind;$pn=$cmd.Parameters.Add('name',[Oracle.ManagedDataAccess.Client.OracleDbType]::Varchar2,128);$pn.Value=$Name;$v=$cmd.ExecuteScalar();$cmd.Dispose();if($v -is [Oracle.ManagedDataAccess.Types.OracleClob]){$v=$v.Value};return [string]$v}
try {
  $cn.Open()
  $ro=$cn.CreateCommand();$ro.CommandText='SET TRANSACTION READ ONLY';[void]$ro.ExecuteNonQuery();$ro.Dispose()
  $ic=$cn.CreateCommand();$ic.CommandText="select sys_context('USERENV','CURRENT_SCHEMA')||'|'||sys_context('USERENV','DB_NAME')||'|'||sys_context('USERENV','INSTANCE_NAME') from dual";$identity=[string]$ic.ExecuteScalar();$ic.Dispose()
  if($identity -notmatch '^RIESGO_LAVADO\|hpprod1\|hpprod1$'){throw 'ORACLE_SOURCE_IDENTITY_MISMATCH'}
  $charsetRows=@(Invoke-Query "select parameter,value from nls_database_parameters where parameter in ('NLS_CHARACTERSET','NLS_NCHAR_CHARACTERSET') order by parameter");$charsets=[ordered]@{};foreach($r in $charsetRows){$charsets[$r.PARAMETER]=$r.VALUE}
  $tables=@(Invoke-Query "select table_name from user_tables where table_name like 'RL_MR_%' order by table_name" | ForEach-Object TABLE_NAME)
  if(-not $tables.Count){throw 'NO_RL_MR_TABLES_FOUND'}
  $columns=@(Invoke-Query "select table_name,column_name,column_id,data_type,data_length,data_precision,data_scale,char_length,char_used,nullable,data_default from user_tab_columns where table_name like 'RL_MR_%' order by table_name,column_id")
  $constraints=@(Invoke-Query "select c.table_name,c.constraint_name,c.constraint_type,c.status,c.validated,c.deferrable,c.deferred,c.r_constraint_name,c.delete_rule,cc.column_name,cc.position,c.search_condition from user_constraints c left join user_cons_columns cc on cc.constraint_name=c.constraint_name and cc.table_name=c.table_name where c.table_name like 'RL_MR_%' order by c.table_name,c.constraint_name,cc.position")
  $indexes=@(Invoke-Query "select i.table_name,i.index_name,i.uniqueness,i.status,ic.column_name,ic.column_position,ic.descend,i.index_type,ie.column_expression from user_indexes i left join user_ind_columns ic on ic.index_name=i.index_name and ic.table_name=i.table_name left join user_ind_expressions ie on ie.index_name=i.index_name and ie.table_name=i.table_name and ie.column_position=ic.column_position where i.table_name like 'RL_MR_%' and i.index_name not like 'SYS_IL%' order by i.table_name,i.index_name,ic.column_position")
  $sequences=@(Invoke-Query "select sequence_name,min_value,max_value,increment_by,cycle_flag,order_flag,cache_size,last_number from user_sequences where sequence_name like 'SEQ_RL_MR_%' order by sequence_name")
  $primary=@(Invoke-Query "select c.table_name,cc.column_name,cc.position from user_constraints c join user_cons_columns cc on cc.constraint_name=c.constraint_name and cc.table_name=c.table_name where c.table_name like 'RL_MR_%' and c.constraint_type='P' order by c.table_name,cc.position")
  $foreign=@(Invoke-Query "select c.table_name,cc.column_name,c.constraint_name,c.r_constraint_name,rc.table_name referenced_table,rcc.column_name referenced_column,cc.position,c.status,c.validated,c.delete_rule from user_constraints c join user_cons_columns cc on cc.constraint_name=c.constraint_name and cc.table_name=c.table_name join user_constraints rc on rc.constraint_name=c.r_constraint_name join user_cons_columns rcc on rcc.constraint_name=rc.constraint_name and rcc.table_name=rc.table_name and rcc.position=cc.position where c.table_name like 'RL_MR_%' and c.constraint_type='R' order by c.table_name,c.constraint_name,cc.position")
  $ddl=[ordered]@{tables=@();indexes=@();sequences=@()}
  foreach($t in $tables){$ddl.tables+=@{name=$t;ddl=(Read-Ddl 'TABLE' $t)}}
  $constraintIndexNames=@(Invoke-Query "select distinct index_name from user_constraints where table_name like 'RL_MR_%' and index_name is not null"|ForEach-Object INDEX_NAME)
  $independentIndexes=@(@($indexes|ForEach-Object INDEX_NAME|Sort-Object -Unique)|Where-Object{$_ -notin $constraintIndexNames})
  $indexNames=$independentIndexes
  foreach($n in $indexNames){$ddl.indexes+=@{name=$n;ddl=(Read-Ddl 'INDEX' $n)}}
  foreach($s in $sequences){$ddl.sequences+=@{name=$s.SEQUENCE_NAME;ddl=(Read-Ddl 'SEQUENCE' $s.SEQUENCE_NAME)}}
  $data=[ordered]@{};$counts=[ordered]@{}
  foreach($t in $tables){$cols=@($columns|Where-Object TABLE_NAME -eq $t|Sort-Object{[int]$_.COLUMN_ID});$keys=@($primary|Where-Object TABLE_NAME -eq $t|Sort-Object{[int]$_.POSITION}|ForEach-Object COLUMN_NAME);$colSql=($cols|ForEach-Object{'"'+$_.COLUMN_NAME+'"'}) -join ',';$order=if($keys.Count){' ORDER BY '+(($keys|ForEach-Object{'"'+$_+'"'}) -join ',')}else{''};$readRows=@(Invoke-Query ('select '+$colSql+' from "'+$schema+'"."'+$t+'"'+$order));$rows=[Collections.Generic.List[object]]::new();foreach($readRow in $readRows){$record=[ordered]@{};foreach($property in $readRow.PSObject.Properties){$record[$property.Name]=$property.Value};$rows.Add($record)};$data[$t]=$rows.ToArray();$counts[$t]=$rows.Count}
  $payload=[ordered]@{format_version=2;captured_at_utc=$utc;profile='PRODUCTION_READONLY_SESSION';identity=$identity;database_charsets=$charsets;scope='USER_OBJECTS_RL_MR_ONLY';row_counts=$counts;data=$data;objects=[ordered]@{tables=$tables;columns=$columns;constraints=$constraints;indexes=$indexes;independent_indexes=$independentIndexes;sequences=$sequences;primary_keys=$primary;foreign_keys=$foreign};ddl=$ddl}
  $json=ConvertTo-Json -InputObject $payload -Depth 100 -Compress
  [IO.File]::WriteAllText($dataFile,$json,[Text.UTF8Encoding]::new($false))
  $sha=(Get-FileHash -LiteralPath $dataFile -Algorithm SHA256).Hash
  $manifest=[ordered]@{format_version=1;data_file=[IO.Path]::GetFileName($dataFile);sha256=$sha;bytes=(Get-Item -LiteralPath $dataFile).Length;captured_at_utc=$utc;identity=$identity;profile='PRODUCTION_READONLY_SESSION';database_charsets=$charsets;tables=$tables.Count;columns=$columns.Count;constraints=@($constraints|ForEach-Object CONSTRAINT_NAME|Where-Object{$_}|Sort-Object -Unique).Count;indexes=@($indexes|ForEach-Object INDEX_NAME|Sort-Object -Unique).Count;independent_indexes=$independentIndexes.Count;sequences=$sequences.Count;rows=[int](($counts.Values|Measure-Object -Sum).Sum);clob_cells=0}
  foreach($t in $tables){$cNames=@($columns|Where-Object{$_.TABLE_NAME -eq $t -and $_.DATA_TYPE -in @('CLOB','NCLOB')}|ForEach-Object COLUMN_NAME);foreach($cName in $cNames){$manifest.clob_cells += @($data[$t]|Where-Object{$null -ne $_[$cName]}).Count}}
  $manifestJson=ConvertTo-Json -InputObject $manifest -Depth 10
  [IO.File]::WriteAllText($manifestFile,$manifestJson,[Text.UTF8Encoding]::new($false))
  Write-Output "CAPTURE=PASS FILE=$([IO.Path]::GetFileName($dataFile)) SHA256=$sha BYTES=$($manifest.bytes) TABLES=$($manifest.tables) COLUMNS=$($manifest.columns) CONSTRAINTS=$($manifest.constraints) INDEXES=$($manifest.indexes) SEQUENCES=$($manifest.sequences) ROWS=$($manifest.rows) CLOB_CELLS=$($manifest.clob_cells) SOURCE=READ_ONLY"
} finally {if($cn.State -eq 'Open'){$cn.Close()};[Oracle.ManagedDataAccess.Client.OracleConnection]::ClearAllPools()}
