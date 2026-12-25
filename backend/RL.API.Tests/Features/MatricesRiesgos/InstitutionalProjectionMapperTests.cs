using RL.API.Features.MatricesRiesgos.Application;
using Xunit;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class InstitutionalProjectionMapperTests
{
    [Fact]
    public void MapDynamicCanonicalFields_ReturnsOnlyRequestedEntityBackedFields()
    {
        InstitutionalProjectionSource source = InstitutionalProjectionTestData.CreateSource();
        var mapper = new InstitutionalProjectionMapper();

        IReadOnlyDictionary<long, DynamicCanonicalFieldValue> result =
            mapper.MapDynamicCanonicalFields(source, [2, 3, 8, 81, 999]);

        Assert.Equal(new long[] { 2, 8, 81 }, result.Keys.Order());
        Assert.Equal(source.Risk.RieCodigo, result[2].Value);
        Assert.Equal(source.Risk.RieNombre, result[8].Value);
        Assert.Null(result[81].Value);
        Assert.DoesNotContain(3, result.Keys);
        Assert.DoesNotContain(999, result.Keys);
    }

    [Fact]
    public void MapDynamicCanonicalFields_DoesNotExpandASelectionToTheWholeRegistry()
    {
        InstitutionalProjectionSource source = InstitutionalProjectionTestData.CreateSource();

        IReadOnlyDictionary<long, DynamicCanonicalFieldValue> result =
            new InstitutionalProjectionMapper().MapDynamicCanonicalFields(source, [2]);

        Assert.Collection(result, field => Assert.Equal(2, field.Key));
    }

    [Fact]
    public void MapDynamicCanonicalFields_EmptySelectionReturnsNoFields()
    {
        InstitutionalProjectionSource source = InstitutionalProjectionTestData.CreateSource();

        IReadOnlyDictionary<long, DynamicCanonicalFieldValue> result =
            new InstitutionalProjectionMapper().MapDynamicCanonicalFields(source, Array.Empty<long>());

        Assert.Empty(result);
    }
}
