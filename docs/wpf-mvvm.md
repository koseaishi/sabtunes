# WPF and MVVM

## Startup and hosting

- Use the .NET Generic Host (`Microsoft.Extensions.Hosting`) in WPF, per Microsoft's "How to use Host Builder" guide.
- Remove `StartupUri` from `App.xaml`. Build the host in `App` (or a `Program.Main`), start it in `OnStartup`, resolve `MainWindow` from DI and show it; stop and dispose the host in `OnExit`.
- `App.xaml.cs` is the composition root: service registration lives in extension methods per layer, e.g. `services.AddSabtunesCore()`, `services.AddSabtunesInfrastructure(configuration)`, `services.AddSabtunesViews()`.
- Long-running background work (scanner queue, thumbnail generator) is an `IHostedService` / `BackgroundService`.
- Register global exception handlers before showing the window.

## MVVM Toolkit (CommunityToolkit.Mvvm 8.x)

- ViewModels inherit `ObservableObject` (or `ObservableRecipient` when they use the messenger) and are `partial`.
- Properties: `[ObservableProperty]` on a private field (`private string _searchText = "";` generates `SearchText`). Use `[NotifyPropertyChangedFor]` for dependent properties and `[NotifyCanExecuteChangedFor]` for commands.
- Commands: `[RelayCommand]` on methods. Async methods produce `AsyncRelayCommand`; take a `CancellationToken` parameter to get cancellation support, and use `AllowConcurrentExecutions = false` (the default) to prevent double-clicks starting two scans.
- Use the `partial void On<Property>Changed(...)` hooks for reactions, not manual `PropertyChanged` subscriptions.
- Cross-ViewModel communication: `WeakReferenceMessenger` with small message records (`TrackChangedMessage`). Never hold strong references from long-lived services to ViewModels.
- ViewModels never reference `System.Windows` types (`Window`, `MessageBox`, `Visibility`, `BitmapImage`). Abstract dialogs, file pickers and clipboard behind small interfaces (`IDialogService`, `IFolderPicker`) implemented in `App`.
- Exception: an `ImageSource` property for artwork is acceptable on item ViewModels only if loaded through an `App`-side image loader; prefer exposing a thumbnail path and letting a converter/loader in the view layer produce the bitmap.

## Custom chrome (owner requirement)

Sabtunes draws its own UI chrome; stock Windows visuals are placeholders only.

- Scrollbars: a custom `ScrollBar` / `ScrollViewer` template in `Themes/`, applied app-wide by implicit style.
- Window title bar: custom, using `WindowChrome` (keep native snap, resize and Aero behavior). Caption buttons are our own.
- Context menus: custom `ContextMenu` / `MenuItem` templates applied app-wide.
- Any new control that would show default Windows chrome gets a themed template before it ships.

## Views and XAML

- Bindings use `x:DataType`-equivalent discipline: set `d:DataContext` with `d:DesignInstance` so bindings are checked by the designer.
- No logic in converters beyond formatting and simple mapping. Converters are stateless and `sealed`; put them in `App/Converters`.
- Styles and templates go in resource dictionaries (`Themes/`), not inline on controls. Colors and sizes are named resources, never repeated literals.
- Use `{Binding Mode=OneWay}` for read-only data; `OneTime` for values that never change (album title in a tile).
- Watch the Output window for binding errors; a binding error is a bug.

## Texts and languages

- Texts are written in English where they are used and looked up when shown: `{views:Phrase 'Play next'}` in XAML, `Phrase.Of`, `Phrase.With` (values) and `Phrase.Count` (a number) in code. Pass them literals, so that `TranslationTests` finds them.
- The translations are in `src/Sabtunes.Core/Application/Languages/phrases.*.json`, by English text. A plugin has files of its own. Japanese has one form for a number, Russian three.
- Never keep a translated text in a static field, and never compare one or use it as a key: the language is only known after startup. Lists that are static hold the English text and translate it in a property.
- Leave room: Russian is about a third longer than English.

## Threading in the UI

- The UI thread owns all `DependencyObject`s. Do not create or modify them from background threads.
- From a ViewModel, `await` the service call; the continuation resumes on the UI thread (no `ConfigureAwait(false)` in ViewModels).
- From non-UI code that must update the UI, use `Dispatcher.InvokeAsync` with the lowest sensible priority (`DispatcherPriority.Background` for non-urgent updates).
- Throttle high-frequency updates. Playback position updates the UI at most every 100–250 ms via a `DispatcherTimer`, not per BASS callback.
- Bulk changes to bound collections: build a new list off-thread and replace the collection, rather than raising thousands of `CollectionChanged` events.

## Virtualization (large lists and the album grid)

From Microsoft's "Optimizing performance: Controls":

- `ListBox`/`ListView` virtualize by default when data-bound. Keep it on: do not wrap them in a `ScrollViewer` or `StackPanel` that gives infinite height, which silently disables virtualization.
- Always set `VirtualizingPanel.VirtualizationMode="Recycling"` so containers are reused.
- Set `VirtualizingPanel.ScrollUnit="Pixel"` for smooth scrolling, and `VirtualizingPanel.CacheLength`/`CacheLengthUnit` to pre-realize a page above and below.
- Grouping can disable virtualization; set `VirtualizingPanel.IsVirtualizingWhenGrouping="True"`.
- Recycled containers keep stale state. Item templates must be fully driven by bindings; never store per-item state on the container.
- WPF's built-in `WrapPanel` does **not** virtualize. The album grid uses `VirtualizingWrapPanel` (NuGet `VirtualizingWrapPanel`, tested to 1M items) as the `ItemsPanel` of a `ListView`, or its `GridView` control.
- UI virtualization limits containers only; data stays in memory. Album item ViewModels must be small (ids, strings, thumb key), not hold bitmaps or track lists.
- Track lists use a `ListView` with a `GridView` view, or a `DataGrid` with `EnableRowVirtualization` and `EnableColumnVirtualization` on.

## Images and artwork

- Load thumbnails off the UI thread:
  1. Read bytes from the thumbnail cache file.
  2. Create a `BitmapImage` with `BeginInit`, `CacheOption = BitmapCacheOption.OnLoad`, `StreamSource = memoryStream`, `DecodePixelWidth = tileSize` (set width only, to keep aspect ratio), `EndInit`.
  3. `Freeze()` it, which makes it safe to hand to the UI thread.
  4. Assign it on the UI thread.
- `CacheOption = OnLoad` is required so the stream can be disposed and the file is not locked.
- Keep decoded thumbnails in a bounded LRU cache keyed by album id. Cancel pending loads for tiles that scroll out of view (cancellation token per container).
- Show a placeholder brush immediately; fade the image in when ready.
- Large "now playing" art: decode at the displayed size, not the original size.

## Code-behind

Allowed: pure view behavior (focus, keyboard shortcuts routed to commands, drag-and-drop visuals, scroll position). Not allowed: data access, business rules, calling services directly.
