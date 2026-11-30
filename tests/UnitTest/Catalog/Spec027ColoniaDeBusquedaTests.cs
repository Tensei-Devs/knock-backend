using AwesomeAssertions;
using Knock.Market.Api.Modules.Catalog.Data;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Xunit;

namespace Knock.UnitTest.Catalog;

public sealed class Spec027ColoniaDeBusquedaTests
{
    [Fact]
    public void A_Neighborhood_Without_The_Active_Flag_Is_Searchable_CA_027_01_CA_027_12()
    {
        var id = ObjectId.GenerateNewId();
        var registry = BsonSerializer.SerializerRegistry;

        var filter = BusquedaSource.SearchableNeighborhood(id)
            .Render(new RenderArgs<BsonDocument>(registry.GetSerializer<BsonDocument>(), registry));

        // Ni la siembra ni las cargas de colonias escriben «activo»: exigir «activo = true» dejaba todas las colonias fuera.
        // Solo queda fuera la que lo tiene en falso.
        filter.ToJson().Should().Be(new BsonDocument
        {
            { "_id", id },
            { "activo", new BsonDocument("$ne", false) },
        }.ToJson());
    }
}
