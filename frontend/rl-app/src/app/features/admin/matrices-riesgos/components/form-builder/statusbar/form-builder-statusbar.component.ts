import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { EstadoFormulario } from '../../../models/matrices-riesgos.models';

import { ActionIconComponent } from '../../../../../../shared/components/action-icon/action-icon.component';
import { InstitutionalTooltipDirective } from '../../../../../../shared/components/institutional-tooltip/institutional-tooltip.directive';

@Component({
  selector: 'app-form-builder-statusbar',
  standalone: true,
  imports: [ActionIconComponent, InstitutionalTooltipDirective],
  templateUrl: './form-builder-statusbar.component.html',
  styleUrls: ['./form-builder-statusbar.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class FormBuilderStatusbarComponent {
  @Input() versionCodigo: string = '';
  @Input() estadoVersion?: EstadoFormulario;
  @Input() soloLectura: boolean = false;
  @Input() seccionesCount: number = 0;
  @Input() catalogosCount: number | null = null;
  @Input() puedeGuardar: boolean = false;
  @Input() puedePublicar: boolean = false;
  @Input() procesando: boolean = false;
  @Input() operacion: 'guardar' | 'publicar' | null = null;
  @Output() cancelar = new EventEmitter<void>();
  @Output() guardar = new EventEmitter<void>();
  @Output() publicar = new EventEmitter<void>();

  get etiquetaModo(): string {
    if (this.operacion === 'publicar') return 'Publicando...';
    if (this.operacion === 'guardar') return 'Guardando...';
    if (this.procesando) return 'Procesando...';
    return this.soloLectura ? 'Solo lectura' : 'Listo para editar';
  }

  get estadoEtiqueta(): string {
    const mapa: Record<EstadoFormulario, string> = {
      DRAFT: 'Borrador', IN_REVIEW: 'En revision', APPROVED: 'Aprobada',
      PUBLISHED: 'Publicada', RETIRED: 'Retirada', ARCHIVED: 'Archivada'
    };
    const estado = this.estadoVersion ? mapa[this.estadoVersion] : 'Modo borrador';
    return this.soloLectura && this.estadoVersion ? `${estado} \u00b7 Solo lectura` : (this.soloLectura ? 'Solo lectura' : estado);
  }
}
