# Known Sky

Known Sky is a C# and WPF study app for Windows. A galaxy holds a subject, its stars hold topics, and planets, moons and asteroids hold as much detail as you need. Each object has its own notes and can have children.

![Decision trees revision flight illustrated using the app’s orbit positions and artwork](Map-preview.png)

## Run the app

Download the [Windows x64 release](https://github.com/DarianRobert/DarianRobert.github.io/releases/download/known-sky-v1.5.1/Known_Sky_Windows_x64.zip), extract the ZIP into a new folder, then run **KnownSky.exe** on a 64-bit Intel or AMD Windows 10/11 PC. The app includes .NET and WPF. Known Sky was previously called Sidereal. Close the previous app before opening Known Sky. Your profiles, notes and study history open automatically. Both **Import file** and **Restore atlas** accept existing `.sidereal` files. New backups and shared atlases use `.knownsky`.

## Study tools in 1.5

- **Read or edit a long lesson.** Select a topic and choose **Expand** or press **F11**. Use **A−** and **A+** to change the reading size. The reader remembers the paragraph and the position within it when you reopen the topic.
- **Follow an ordered route.** Open **Constellations → First 30 minutes** in the handbook and use **Next** to visit pages 2, 4 and 15. In **Edit this constellation**, select a numbered stop and choose **Move earlier** or **Move later**.
- **Mark a diagram.** Open an image in a note, choose an arrow, label, highlight or pen, and draw on the image. For a label, type the text and click its anchor. Choose **Save annotations**. **Show annotations** switches between your marks and the original.
- **Practise recall.** In a topic's notes, choose **+ Question**. A fill-in-the-blank prompt uses three underscores in place of the answer. A multiple-choice prompt takes one choice per line. Both can show an explanation when you check your response. The practice atlas has working examples under **Bayes’ theorem** and **Confusion matrix**. When a flight first completes a branch, the map centres the landing and displays the covered count.
- **Plan an assessment.** Open **Workspace → Exam or interview planner → New assessment**. Enter the date, select your available weekdays and choose topics. Each topic gets a study session and a revision session before the assessment. Select a session to open it, mark it complete or change its date. **Reschedule unfinished from today** spreads outstanding sessions over your remaining available days. Choose **Save plan** before closing.
- **Explore a busy system.** A **+N** badge opens its grouped objects. Zooming in reveals more individual names. At a system boundary, the map names the destination and waits for a further scroll. **Workspace → Map motion and zoom** controls the wheel speed, entry and exit thresholds, orbit speed, camera movement and background. **Quiet reading** and **Low power** are available there.
- **Identify a subject.** Choose **··· → Rename or change level** on a top-level topic. Select its palette, pixel emblem and surface pattern. Its planets inherit the surface and the same subject badge appears in the notes.
- **Use the keyboard or a screen reader.** Press **F6** for the map, use the arrow keys to select a body, and press **R** to revise it. **F1** opens the shortcut reference. Map objects expose their level, coverage and actions to Windows UI Automation. **Workspace → Appearance → High contrast** provides a high-contrast theme. Windows contrast themes take effect automatically.

Personal backups include schedules and reading positions. Shared atlases include diagram annotations, subject artwork, routes and question formats. Known Sky can open backups from Sidereal 1.4 and 1.5.

## Share an atlas

Choose **My atlases** at the lower left of the map, or find it in **Workspace**. This chooser belongs to the current profile.

| To | Choose |
| --- | --- |
| Try the included C# and Java handbook | **My atlases → Import handbook example → Add and open** |
| Open a classmate’s file | **My atlases → Import file…**. Review its title, author if supplied, and counts. Choose **Add and open**. |
| Share the open atlas | **Workspace → Share this atlas…**. Enter a title, optionally credit the author, and choose where to save the `.knownsky` file. Send that file to the other person. |
| Switch back | **My atlases → Personal atlas → Open atlas**. Imported copies also appear in this list. |

Each import creates a separate editable atlas. Your own notes, diagrams and revision history stay in their original atlas. A shared file carries the hierarchy, study levels, notes and code, full-size images, labelled connections, constellations and revision questions. The recipient starts at the overview with fresh revision progress. Profiles remember their last open atlas. Importing the same file again creates a numbered copy.

The handbook has seven subject galaxies, 32 lesson stars and 77 revision questions. All 33 original pages are embedded as zoomable images. For a short first session, open **Constellations → First 30 minutes**. For a slower C# exercise, explore **Worked examples → Trace a method → C# example**. Select code to copy it. The planet **Trace the total** holds the two revision questions for that lesson. Notes you write in your copy will travel with your next export.

The example is also an ordinary file, **Examples/Graduate_Software_Engineering_Handbook.knownsky**. It uses the same importer as any atlas you receive. **My atlases → Import file…** also accepts older Sidereal backups as additional atlases.

## Profiles and existing atlases

Your previous atlas appears under **My atlas**. It opens from its original data folder, including notes, images, links, revision scores and saved camera position. **Profiles → Edit profile** lets you rename it or choose a pixel mission patch.

Choose **Profiles → New profile**, enter a name, select a patch and click **Create profile**. The new profile starts with a blank personal atlas and its own guided example. With several profiles on one installation, the chooser appears at launch. Inside the app, use **Profiles → Open profile** to switch people. Pending personal edits are saved before switching. The title bar and status bar identify the active person.

Profiles work offline within the current Windows account. Anyone sharing that Windows account can select a profile. The data folder keeps its original name for compatibility. The original atlas is at `%LOCALAPPDATA%\Sidereal\Atlas`. Added profiles store their data under `%LOCALAPPDATA%\Sidereal\Profiles` in folders with stable IDs. A rename leaves the associated folder in place.

## First flight

The pixel rocket launches from the surface, then the tutorial welcome screen stays open until you choose an action. Choose **Start tutorial** to try the eight stops. New profiles and profiles that have never seen this edition of the tutorial see the welcome. **Open my atlas** takes you directly to your own work. The **Guide** button in the top bar reopens the introduction whenever you need it.

The tutorial uses a separate practice atlas. **Next** advances one stop. **Pause tutorial** returns to personal notes and remembers the stop. **Guide → Resume tutorial** continues in a fresh example when the previous visit has ended. **Workspace → Export atlas with images** during practice keeps your edits to the example. **Workspace → Open example atlas** opens it for free exploration. A portable copy is included in `Examples/First-flight.knownsky`.

At **Land a revision rocket**, the Decision trees planet has three questions across the planet and its moons. Two are already covered. Choose **Start revision → Reveal answer → I knew it → Return to atlas** for a landing. Choose **Needs practice** for a question you want to revisit. Naïve Bayes has a rocket holding in orbit and Nearest neighbours already has one on its surface.

**Guide → Replay launch** plays the full film once. Under **Workspace → Appearance → Launch animation**, choose **Follow Windows**, **Always animate** or **Off**. Follow Windows shows a still launch card with reduced motion. **Esc** or **Skip launch** advances to the next screen. Appearance also offers dark, light and custom palettes, saved separately for each profile.

## Use the atlas

| Action | Control |
| --- | --- |
| Read a topic | Click its object or its label. |
| Pan and zoom | Drag empty space and turn the mouse wheel. The point under the cursor stays in place. |
| Enter a system | Double-click an object or click **Explore** in its notes. Scrolling in over a child with its own topics also opens it once you pass the zoom threshold. |
| Return to the parent | Choose **Up one level**, press **Alt+Left**, or scroll out past the minimum overview scale. |
| Fit the current system | Click the zoom percentage. With the map focused, press **Home**. |
| Navigate with the keyboard | With the map focused, use left/right to select nearby entries in the map list, **Enter** to explore, **Backspace** to go up, and **+ / −** to zoom. |
| Search | Press **Ctrl+K**. Search names, subject paths, note text or image captions, and open a result. |
| Give the map more room | Drag the divider or choose **Hide notes**. |
| Pause or resume motion | Use **Pause orbits** on the map to hold objects where they are. **Resume orbits** continues from those positions. |
| Set your motion preference | Choose **Workspace → Orbit motion → Follow Windows**, **Animate** or **Pause**. The app remembers the choice. |

At the atlas level the galaxies travel around a common centre while their spiral arms turn. A solitary galaxy spins in place. Open **Machine Learning** in the sample atlas to see its topic stars orbiting the galaxy and their smaller planets moving with them. Open **Classification** to see its planets in detail, including the moons of **Decision trees**. You can click a smaller companion to read its own notes. An overview shows up to three children beside each primary object when there is room. Enter any object to see all its direct children.

New workspaces and workspaces that had the original default motion setting follow Windows animation preferences. Earlier workspaces with motion enabled keep it enabled. Orbits hold their positions when the app is in the background.

**Build your own hierarchy.** Open **Atlas → + Subject** for a new galaxy. Enter it to add its first topic. **+ Child topic** in the notes panel adds a child to the selected object. Under **Workspace → Customise study levels**, change the default names, celestial objects and order, or add your own levels. When a branch reaches the last preset, it can keep growing at that level. Individual topics can use any level. The **···** button beside a topic title lets you change its name, level, appearance or parent.

**Connect different branches.** Choose **+ Link topic** in the notes panel and write a label such as “requires” or “compare with”. The destination displays the incoming connection. **Constellations → New constellation** groups any two or more objects across the atlas. Opening a constellation shows its members together. A member keeps its original place in the hierarchy.

**Place a diagram inside a note.** Choose **Edit note**, put the cursor at the insertion point, and click **+ Image**. The editor preserves the text on both sides of the cursor. You can insert several files, drag files onto a paragraph, paste a screenshot with **Ctrl+V**, add a caption or rearrange note blocks. Click an image in reading mode to enlarge it and inspect the details.

For source code, choose **Edit note → + Code**. Code blocks preserve indentation and can be selected and copied in reading mode.

The editor accepts PNG, JPEG, BMP, GIF, TIFF and self-contained static SVG files. Raster images keep their pixel dimensions. Multi-frame images use their first frame. SVG diagrams render to a local PNG with their aspect ratio preserved. For diagrams that rely on external files or HTML text layout, export a PNG from the drawing app. Known Sky keeps its own copies, so you can rename or move the originals.

**Practise recall.** Add questions and answers in the revision section of a topic’s notes. Click its rocket or **Revise** to review the whole branch. The flight starts with outstanding questions. The progress text gives the covered and total counts. A landed rocket can fly again if you add a question or change a rating.

## Saving and moving between PCs

Changes save automatically, and **Ctrl+S** saves immediately. When you close Known Sky, it remembers the current system, selected topic and orbital positions. Notes and images stay in the selected profile’s data folder. The app retains the previous working save to recover from a damaged current file.

Choose **Workspace → Export atlas with images** to make a `.knownsky` backup. The backup contains the complete hierarchy, notes, pictures, levels, links, constellations and recall questions. On another PC, select the receiving profile and use **Workspace → Restore atlas**. Theme and tutorial preferences belong to the local profile. Restore asks before replacing the open atlas and keeps the backed-up ratings and view. Use **Import file…** to keep a separate study copy with fresh progress. A profile’s imported atlases live in its `SharedAtlases` directory.

## Open the source in Visual Studio

Open **KnownSky.sln** with Visual Studio on Windows, the **.NET desktop development** workload, and the **.NET 10 SDK**. Set **KnownSky** as the startup project and press **F5**. The first source build restores its NuGet dependencies.

| Start here | What you can follow |
| --- | --- |
| `src/KnownSky.Core/StudyModel.cs` | A topic’s title, parent, study level, note blocks and recall question. |
| `src/KnownSky.Core/Atlas.cs` | Creating a child, moving a branch and keeping cross-links intact. |
| `src/KnownSky/MainWindow.xaml` and `MainWindow.xaml.cs` | How the map, navigation and notes panel fit together. |
| `src/KnownSky.Core/OrbitScene.cs` | How each object orbits its parent and how a planet’s position includes its star’s motion. |
| `src/KnownSky.Core/MapMath.cs` and `src/KnownSky/Views/StarMap.cs` | How elapsed time advances an orbit and how cursor-centred zoom and system transitions work. |
| `src/KnownSky/Views/Theme.xaml` | The popup colours, focus indicators and templates used by the menu and note controls. |
| `src/KnownSky/Views/FieldNotes.cs` and `src/KnownSky.Core/NoteInsertion.cs` | How an image splits the paragraph at the caret. |
| `src/KnownSky.Core/AtlasCollection.cs` and `src/KnownSky/MainWindow.Sharing.cs` | How a file becomes a preview, an independent copy and an open atlas. |
| `src/KnownSky.Core/AtlasStore.cs` | Local saves, image deduplication, portable backups and recovery. |
| `src/KnownSky.Core/Revision.cs` | How child questions count toward a landing and how the rocket approaches the surface. |
| `src/KnownSky.Core/FirstFlight.cs` and `src/KnownSky/MainWindow.Guidance.cs` | The eight tutorial stops and the switch between practice and personal notes. |
| `src/KnownSky.Core/ProfileCatalog.cs` and `src/KnownSky/MainWindow.Profiles.cs` | How profile selection saves the current atlas and opens a separate one, and how upgrades find existing notes. |
| `src/KnownSky.Core/LaunchSequence.cs` and `src/KnownSky/Views/LaunchScreen.xaml.cs` | How a first rendered frame starts the pixel film and how the launch hands control to the chooser or tutorial. |
| `src/KnownSky.Core/Appearance.cs` | How theme colours stay readable and preferences survive a restart. |
| `src/KnownSky.Core/StudyTools.cs` and `StudyPlan.cs` | Question formats, annotation coordinates, zoom boundaries and session scheduling. |
| `src/KnownSky/Views/DiagramSurface.cs` and `StarMap.Accessibility.cs` | Non-destructive annotation drawing and accessible actions for individual map objects. |
| `checks/Program.cs` and `StudyToolsChecks.cs` | Executable examples that exercise the underlying rules. |

For a small first change, open `MapMath.cs`, find the angle values in `OrbitLayout`, and predict where a planet will move before running the app. To practise debugging, put a breakpoint in `Camera.ZoomAt` and watch the zoom and offset change under your cursor.

The core checks run on Windows or Linux with the .NET 10 SDK.

```shell
dotnet run --project checks/KnownSky.Checks.csproj -c Release
```

The native desktop regression checks run in a signed-in Windows desktop with the .NET 10 SDK. They start the real app in temporary folders and exercise the visible launch, tutorial, profile picker, handbook preview and atlas switching.

```shell
dotnet run --project windows-checks/KnownSky.WindowsChecks.csproj -c Release
```

Rebuild the standalone Windows executable with the command below.

```shell
dotnet publish src/KnownSky/KnownSky.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The space artwork and sample diagram are included in the project. Font and third-party notices are in `src/KnownSky/Fonts` and `notices`.
