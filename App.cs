using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal sealed class App : Component
{
    public override Element Render() => Component<BassoonShell>();
}
