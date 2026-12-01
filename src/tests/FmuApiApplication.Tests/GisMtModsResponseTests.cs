using FmuApiDomain.GisMt.Models;
using Xunit;

namespace FmuApiApplication.Tests;

public class GisMtModsResponseTests
{
    [Fact]
    public void Разбирается_объект_с_nextPage()
    {
        var response = GisMtModsResponse.Parse("""
            {
              "result": [
                {
                  "address": "край Красноярский, г. Красноярск, ул. 60 лет Октября, д 34",
                  "fiasId": "fias-1",
                  "inn": "246109570307",
                  "productGroups": ["milk"]
                }
              ],
              "total": 32,
              "nextPage": true
            }
            """);

        Assert.True(response.NextPage);
        var place = Assert.Single(response.Mods);
        Assert.Equal("край Красноярский, г. Красноярск, ул. 60 лет Октября, д 34", place.Address);
        Assert.Equal("fias-1", place.FiasId);
    }

    [Fact]
    public void Разбирается_голый_массив()
    {
        var response = GisMtModsResponse.Parse("""
            [ { "address": "адрес", "fiasId": "", "kpp": "" } ]
            """);

        Assert.False(response.NextPage);
        Assert.Single(response.Mods);
    }

    [Fact]
    public void Пустой_ответ_даёт_пустой_список()
    {
        Assert.Empty(GisMtModsResponse.Parse("").Mods);
    }
}
