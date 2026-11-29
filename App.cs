using static Microsoft.UI.Reactor.Factories;

namespace Zune;

internal sealed class App : Component
{
    public override Element Render() => Component<ZuneShell>();
}
