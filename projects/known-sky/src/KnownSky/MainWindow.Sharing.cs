using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using KnownSky.Core;

namespace KnownSky;

public partial class MainWindow
{
    private AtlasEntry activeEntry = AtlasCollection.Personal;
    private const string AtlasExtension = ".knownsky";
    private const string AtlasSaveFilter = "Known Sky atlas (*.knownsky)|*.knownsky";
    private const string AtlasOpenFilter = "Known Sky and Sidereal atlases (*.knownsky, *.sidereal)|*.knownsky;*.sidereal";
    private const string HandbookFile = "Graduate_Software_Engineering_Handbook.knownsky";
    private bool transferring;
    private AtlasCollection Shelf => profiles.AtlasesFor(activeProfile!.Id);

    private async void MyAtlasesClick(object sender, RoutedEventArgs e) => await BrowseAtlases();

    private async Task BrowseAtlases()
    {
        if (transferring || practice != null || activeProfile == null) return;
        try
        {
            var picker = new AtlasShelf(this, Shelf.Entries(), activeEntry.Id, activeProfile.Name);
            if (picker.ShowDialog() != true) return;
            switch (picker.Choice)
            {
                case ShelfAction.Import: await PickImport(); break;
                case ShelfAction.Handbook:
                    await ImportSharedFile(Path.Combine(AppContext.BaseDirectory, "Examples", HandbookFile)); break;
                case ShelfAction.Share: await ShareCurrent(); break;
                case ShelfAction.Open when picker.Picked != activeEntry.Id:
                    await OpenSharedCopy(picker.Picked); break;
            }
        }
        catch (Exception e) { if (!closed) Sheet.Notice(this, "Could not open My atlases. " + e.Message); }
    }

    private async Task PickImport()
    {
        var file = new OpenFileDialog { Title = "Import a shared atlas", Filter = AtlasOpenFilter };
        if (file.ShowDialog(this) == true) await ImportSharedFile(file.FileName);
    }

    private bool BeginTransfer(string message)
    {
        if (transferring || closed || activeProfile == null || practice != null) return false;
        if (!SavePersonalView())
        {
            Sheet.Notice(this, "Your current changes could not be saved. Use Ctrl+S to retry.");
            return false;
        }
        transferring = true;
        AtlasSurface.IsEnabled = false;
        BusyText.Text = message;
        BusyLayer.Visibility = Visibility.Visible;
        return true;
    }

    private void EndTransfer()
    {
        transferring = false;
        AtlasSurface.IsEnabled = true;
        if (closed) return;
        BusyLayer.Visibility = Visibility.Collapsed;
        BusyText.Text = "Opening atlas…";
        Map.Focus();
    }

    internal async Task ImportSharedFile(string file)
    {
        if (!BeginTransfer("Checking the atlas and its images…")) return;
        bool added = false;
        try
        {
            var shelf = Shelf;
            using var pending = await Task.Run(() => shelf.Prepare(file));
            if (closed || new ImportAtlasSheet(this, pending, activeProfile!.Name).ShowDialog() != true) return;
            BusyText.Text = "Adding atlas…";
            var next = await Task.Run(pending.Add);
            added = true;
            if (!closed) OpenInProfile(shelf, next);
        }
        catch (Exception e)
        {
            if (!closed) Sheet.Notice(this, (added ? "The copy was added to My atlases, but could not be opened. " : "Could not import this atlas. ") + e.Message);
        }
        finally { EndTransfer(); }
    }

    private async Task OpenSharedCopy(Guid id)
    {
        if (!BeginTransfer("Opening atlas…")) return;
        try
        {
            var shelf = Shelf;
            var next = await Task.Run(() => shelf.Open(id));
            if (!closed) OpenInProfile(shelf, next);
        }
        catch (Exception e) { if (!closed) Sheet.Notice(this, "Could not open this atlas. " + e.Message); }
        finally { EndTransfer(); }
    }

    private void OpenInProfile(AtlasCollection shelf, AtlasContents next)
    {
        shelf.Select(next.Entry.Id);
        saveTimer.Stop();
        unsaved = false;
        activeEntry = next.Entry;
        atlas = next.Atlas;
        store = next.Store;
        BindNotes(store);
        UpdateProfileHeading();
        RestoreView(activeEntry.Id == Guid.Empty ? null : orbitMode);
        BusyLayer.Visibility = Visibility.Collapsed;
        Map.Arrive();
        SaveLabel.Text = "Saved on this device";
        SaveLabel.ToolTip = activeEntry.Name;
        if (store.RecoveryNotice is string notice) Sheet.Notice(this, notice);
    }

    private async Task ShareCurrent()
    {
        if (transferring || activeProfile == null || practice != null) return;
        var initial = activeEntry.Details;
        if (activeEntry.Id == Guid.Empty)
        {
            var roots = atlas.Children(null);
            string name = roots.Count == 1 ? roots[0].Title : "My study atlas";
            initial = new(1, name[..Math.Min(96, name.Length)]);
        }
        var form = new ShareAtlasSheet(this, initial);
        if (form.ShowDialog() != true || form.Details is not ShareDetails details) return;
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var filename = new string(details.Title.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).TrimEnd(' ', '.');
        var save = new SaveFileDialog { Title = "Export shared atlas", DefaultExt = AtlasExtension, AddExtension = true,
            Filter = AtlasSaveFilter, FileName = filename + AtlasExtension };
        if (save.ShowDialog(this) != true || !BeginTransfer("Packing notes and images…")) return;
        string path = save.FileName;
        try
        {
            await Task.Run(() => store.ExportShared(path, atlas, details));
            if (!closed) { SaveLabel.Text = "Shared file exported"; SaveLabel.ToolTip = path; }
        }
        catch (Exception e) { if (!closed) Sheet.Notice(this, "Could not export this atlas. " + e.Message); }
        finally { EndTransfer(); }
    }
}
