namespace KnownSky.Core;
public sealed class PracticeWorkspace : IDisposable
{
    private readonly string directory;
    public AtlasStore Store { get; }
    public Atlas Atlas { get; }

    public PracticeWorkspace(byte[] diagram)
    {
        directory = Path.Combine(Path.GetTempPath(), "KnownSky-practice-" + Guid.NewGuid().ToString("N"));
        Store = new AtlasStore(directory);
        try
        {
            Atlas = Store.LoadOrCreate(() => Sample.Create(Store.StoreImage(diagram)));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
