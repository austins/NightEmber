# AGENTS.md

`README.md` is the user-facing spec. When behavior, settings, or keyboard shortcuts change, update it in the same
change.

## Verify

- Done means `dotnet test` passes. It builds with analyzers as errors, so it is also the lint.
- Run one class with `dotnet test --treenode-filter "/*/*/ClassName/*"` (TUnit on Microsoft.Testing.Platform).
- Verify through tests rather than launching `NightEmber.exe`, which tints the real displays and spawns a watchdog.

## Conventions

- XML-document types and interface members with intent and caveats; implementing members stay bare.
- Give every `#pragma warning disable` a trailing comment saying why.
- Name tests `Member_Scenario_Expectation` with `// Arrange`, `// Act`, `// Assert` sections.
- Use internal test classes with public `[Test]` methods. Await TUnit assertions, for example
  `await Assert.That(actual).IsEqualTo(expected);`.
- Prefer `IsEquivalentTo(...)` for collections and whole-object comparisons—for top-level collections, pass
  `CollectionOrdering.Matching` when order matters (`IsEquivalentTo` ignores order by default; whole-object
  `IsEquivalentTo` compares nested collections in order). Keep direct property assertions when checking a subset of
  an object's fields.
- When a test needs cancellation, declare a `CancellationToken cancellationToken` parameter and pass it to the operation.
- Isolate side effects behind internal interfaces with hand-written fakes, as in `AppControllerTests.FakeRuntime`.
- Run Avalonia code in tests through `await AvaloniaTestHelper.RunAsync(async () => ...)`. It dispatches onto one shared
  `Avalonia.Headless` UI thread with a fresh `App` per call. Call `AvaloniaTestHelper.FlushDispatcher()` before assertions
  that depend on queued work.
- Tests run fully in parallel, so each owns its temp files and state.

## Avalonia

- Track text edits with `TextChanging`, which is synchronous. `TextChanged` is posted and arrives after programmatic
  updates finish.
- Set `AutomationProperties.Name` explicitly on controls whose content has an access-key underscore; otherwise the
  underscore leaks into the automation name.
- The XAML previewer needs `Program.BuildAvaloniaApp` and the parameterless `MainWindow` constructor.
- Publish is trimmed. Settings JSON uses the source-generated `SettingsJsonContext` and COM uses
  `[GeneratedComInterface]`, because reflection-based JSON and built-in COM (so `dynamic` COM) are unavailable.
- Publish is single-file, not Native AOT. AOT cannot embed native DLLs, so `libSkiaSharp.dll`, `libHarfBuzzSharp.dll`
  and `av_libglesv2.dll` would ship beside the exe and release downloads would no longer be one file. AOT also needs a
  Windows build host and warns that two Avalonia DirectComposition methods always throw.
