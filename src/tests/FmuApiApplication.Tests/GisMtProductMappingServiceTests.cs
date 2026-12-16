using CSharpFunctionalExtensions;
using FmuApiApplication.ProductGroups;
using FmuApiDomain.CentralServiceExchange.Models;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.TrueApi.MarkData;
using Xunit;

namespace FmuApiApplication.Tests;

public class GisMtProductMappingServiceTests
{
    [Fact]
    public async Task ListDefaults_возвращает_копию_дефолтов()
    {
        var service = new GisMtProductMappingService(new MutableParameters());

        var defaults = await service.ListDefaults();

        Assert.Contains(defaults, item => item.AtolCode == 43 && item.TrueApiGroupId == TrueApiGroup.Radio);
        Assert.Contains(defaults, item => item.AtolCode == 44 && item.TrueApiGroupId == TrueApiGroup.Gadgets);
    }

    [Fact]
    public async Task List_пустой_конфиг_засевает_дефолтами()
    {
        var parameters = new MutableParameters { Value = new Parameters() };
        var service = new GisMtProductMappingService(parameters);

        var list = await service.List();

        Assert.Equal(AtolToTrueApiGroupMap.Defaults.Count, list.Count);
        Assert.True(parameters.UpdateCount > 0);
    }

    [Fact]
    public async Task Delete_не_возвращает_группу_после_List()
    {
        var parameters = new MutableParameters
        {
            Value = new Parameters
            {
                GisMtProductMappings = AtolToTrueApiGroupMap.CopyDefaults()
            }
        };
        var service = new GisMtProductMappingService(parameters);

        Assert.True(await service.Delete(43));

        var list = await service.List();

        Assert.DoesNotContain(list, item => item.AtolCode == 43);
        Assert.DoesNotContain(parameters.Value.GisMtProductMappings, item => item.AtolCode == 43);
    }

    [Fact]
    public async Task FillDefaults_полностью_заменяет_маппинг()
    {
        var parameters = new MutableParameters
        {
            Value = new Parameters
            {
                GisMtProductMappings =
                [
                    new GisMtProductMapping
                    {
                        AtolCode = 4,
                        TrueApiGroupId = TrueApiGroup.Tobaco,
                        Name = "Кастом",
                        CheckSmp = false
                    }
                ]
            }
        };
        var service = new GisMtProductMappingService(parameters);

        var filled = await service.FillDefaults();

        Assert.Equal(AtolToTrueApiGroupMap.Defaults.Count, filled.Count);
        Assert.Equal("Табачная продукция", filled.Single(item => item.AtolCode == 4).Name);
        Assert.True(filled.Single(item => item.AtolCode == 4).CheckSmp);
        Assert.Contains(filled, item => item.AtolCode == 44);
    }

    private sealed class MutableParameters : IParametersService
    {
        public Parameters Value { get; set; } = new();
        public int UpdateCount { get; private set; }

        public Parameters Current() => Value;

        public Task<Parameters> CurrentAsync() => Task.FromResult(Value);

        public Task UpdateAsync(Parameters parameters)
        {
            Value = parameters;
            UpdateCount++;
            return Task.CompletedTask;
        }

        public Task<Result> ApplyFromCentral(FmuApiSetting value) => Task.FromResult(Result.Success());
    }
}
