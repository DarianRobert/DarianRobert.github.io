using System;
using System.IO;
using System.Threading;
using System.Windows;
using KnownSky.Core;

namespace KnownSky;

public partial class App : Application
{
    private readonly string dataRoot;
    private readonly string instanceName;
    private Mutex? singleInstance;
    private FileStream? workspaceLock;

    // Both names use the original profile directory and process lock so upgrades open the same atlas safely.
    public App() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sidereal"),
        @"Local\Sidereal.StudyAtlas.v1") { }

    internal App(string dataRoot, string instanceName)
    {
        this.dataRoot = dataRoot;
        this.instanceName = instanceName;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        singleInstance = new Mutex(true, instanceName, out bool first);
        if (!first)
        {
            MessageBox.Show("A copy of Known Sky or Sidereal is already open. Close it before starting Known Sky.", "Known Sky 1.5.1");
            Shutdown();
            return;
        }

        try
        {
            Directory.CreateDirectory(dataRoot);
            try
            {
                workspaceLock = new FileStream(Path.Combine(dataRoot, "session.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
            {
                MessageBox.Show("This atlas is already open in another Windows session.", "Known Sky 1.5.1");
                Shutdown();
                return;
            }
            var profiles = new ProfileCatalog(dataRoot);
            AppearanceManager.UseProfile(profiles.PreferencesFor(profiles.Active.Id));
            EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ContextMenu), System.Windows.Controls.ContextMenu.OpenedEvent, new RoutedEventHandler(Transitions.Opened));
            MainWindow = new MainWindow(profiles);
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Known Sky could not open", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    internal static byte[] ExampleDiagram()
    {
        using var source = GetResourceStream(new Uri("/KnownSky;component/Art/example-tree.png", UriKind.Relative))!.Stream;
        using var bytes = new MemoryStream();
        source.CopyTo(bytes);
        return bytes.ToArray();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        workspaceLock?.Dispose();
        singleInstance?.Dispose();
        base.OnExit(e);
    }
}
