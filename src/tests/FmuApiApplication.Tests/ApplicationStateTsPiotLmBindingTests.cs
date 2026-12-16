using FmuApiApplication.State;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Привязка экземпляра ТС ПИоТ и признак подключённого ЛМ в рабочем состоянии.
/// </summary>
public class ApplicationStateTsPiotLmBindingTests
{
    [Fact]
    public void Сохраняет_instanceId_и_признак_подключения()
    {
        var state = new ApplicationState();

        state.UpdateTsPiotLmBinding(1, "0123456789", lmConnected: true);

        Assert.Equal("0123456789", state.TsPiotInstanceId(1));
        Assert.True(state.TsPiotLmConnected(1));
    }

    [Fact]
    public void Пустой_instanceId_очищает_привязку()
    {
        var state = new ApplicationState();
        state.UpdateTsPiotLmBinding(1, "0123456789", lmConnected: true);

        state.UpdateTsPiotLmBinding(1, string.Empty, lmConnected: false);

        Assert.Null(state.TsPiotInstanceId(1));
        Assert.False(state.TsPiotLmConnected(1));
    }

    [Fact]
    public void Без_привязки_подключение_ложно()
    {
        var state = new ApplicationState();

        Assert.Null(state.TsPiotInstanceId(1));
        Assert.False(state.TsPiotLmConnected(1));
    }
}
