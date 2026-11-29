using System.Windows;
using MediaStation.App.Platform.Window;

namespace MediaStation.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // DW-31 (AD-8, AD-15): ghosting goes off here, before base.OnStartup and CompositionRoot.Start, so before the first window of the process.
        WindowGhostingStartup.Run(
            e.Args,
            new Win32WindowGhosting(),
            () =>
            {
                base.OnStartup(e);
                CompositionRoot.Start(this, e.Args);
            });
    }
}
