using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CrusaderWars.client;
using CrusaderWars.mod_manager;
using Xunit;
// The form class CrusaderWars.Options is shadowed by this file's namespace
// (CrusaderWars.Tests.Options), so alias it.
using OptionsForm = CrusaderWars.Options;

namespace CrusaderWars.Tests.Options
{
    /// <summary>
    /// Tests for the "refresh playthrough tabs immediately after a game path is set" feature
    /// (plan Phase 3). Covers Options.RefreshPlaythroughTabs(), the ChangePathSettings ->
    /// refresh integration, thread-safety (Invoke marshalling), and edge cases
    /// (missing Paths.xml, no duplicate tabs).
    ///
    /// The production code resolves settings/, unit_mappers/ and logs relative to the process
    /// CWD, so each test swaps the CWD into a disposable temp root (same pattern as
    /// UnitsCardsNamesMigrationTests). WinForms controls require an STA thread, so every
    /// scenario runs inside RunOnSta. The class lives in a DisableParallelization collection
    /// because CWD and Properties.Settings are process-wide.
    /// </summary>
    [CollectionDefinition(nameof(RefreshPlaythroughTabsCollection), DisableParallelization = true)]
    public class RefreshPlaythroughTabsCollection { }

    [Collection(nameof(RefreshPlaythroughTabsCollection))]
    public class RefreshPlaythroughTabsTests : IDisposable
    {
        private const string AttilaOnlyTag = "AttilaOnlyTag";
        private const string Rome2OnlyTag = "Rome2OnlyTag";

        private readonly string _root;
        private readonly string _originalCwd;
        private readonly string _origAttilaPath;
        private readonly string _origRome2Path;

        public RefreshPlaythroughTabsTests()
        {
            _originalCwd = Directory.GetCurrentDirectory();
            _root = Path.Combine(Path.GetTempPath(), $"CC_RefreshTabs_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_root);
            Directory.SetCurrentDirectory(_root);

            // Fixture layout mirroring the app's CWD-relative structure.
            Directory.CreateDirectory(Path.Combine(_root, "settings"));
            Directory.CreateDirectory(Path.Combine(_root, "unit_mappers", "attila"));
            Directory.CreateDirectory(Path.Combine(_root, "unit_mappers", "rome_2"));

            // Schema-valid UnitMappers.xml (avoids the ValidationHelper MessageBox path).
            File.WriteAllText(Path.Combine(_root, "settings", "UnitMappers.xml"),
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                "<UMOptions>\n" +
                $"  <UnitMappers name=\"{AttilaOnlyTag}\">False</UnitMappers>\n" +
                $"  <UnitMappers name=\"{Rome2OnlyTag}\">False</UnitMappers>\n" +
                "  <UnitMappers name=\"Custom\">False</UnitMappers>\n" +
                "</UMOptions>");

            // Mapper folders: one Attila-only, one Rome 2-only (tag.txt is all that is required).
            CreateMapperFolder("attila", "Mapper_AttilaOnly", AttilaOnlyTag);
            CreateMapperFolder("rome_2", "Mapper_Rome2Only", Rome2OnlyTag);

            // Save and clear the game-path settings so tests start from a known state.
            _origAttilaPath = ModOptions.GetGamePath("attila");
            _origRome2Path = ModOptions.GetGamePath("rome_2");
            ModOptions.SetGamePath("attila", string.Empty);
            ModOptions.SetGamePath("rome_2", string.Empty);
        }

        public void Dispose()
        {
            ModOptions.SetGamePath("attila", _origAttilaPath);
            ModOptions.SetGamePath("rome_2", _origRome2Path);
            Directory.SetCurrentDirectory(_originalCwd);
            try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
            catch { /* best-effort cleanup */ }
        }

        // ── TC-REFRESH-001/002 + unit test: RefreshPlaythroughTabs rebuilds and enables tabs ──

        [Fact]
        public void RefreshPlaythroughTabs_NoPathsConfigured_DisablesGameSpecificTabs()
        {
            RunOnSta(() =>
            {
                using var form = CreateOptionsForm();
                form.RefreshPlaythroughTabs();

                var buttons = GetTabButtons(form);
                Assert.Equal(3, buttons.Count); // AttilaOnlyTag, Rome2OnlyTag, Custom
                Assert.False(ButtonForTag(form, AttilaOnlyTag).Enabled);
                Assert.False(ButtonForTag(form, Rome2OnlyTag).Enabled);
                Assert.True(ButtonForTag(form, "Custom").Enabled);
            });
        }

        [Fact]
        public void RefreshPlaythroughTabs_AttilaPathSet_EnablesAttilaOnlyTabImmediately()
        {
            RunOnSta(() =>
            {
                using var form = CreateOptionsForm();
                form.RefreshPlaythroughTabs();
                Assert.False(ButtonForTag(form, AttilaOnlyTag).Enabled);

                ModOptions.SetGamePath("attila", @"C:\Games\Attila\Attila.exe");
                form.RefreshPlaythroughTabs();

                Assert.True(ButtonForTag(form, AttilaOnlyTag).Enabled);
                Assert.False(ButtonForTag(form, Rome2OnlyTag).Enabled); // Rome 2 still unconfigured
            });
        }

        [Fact]
        public void RefreshPlaythroughTabs_Rome2PathSet_EnablesRome2OnlyTabImmediately()
        {
            RunOnSta(() =>
            {
                using var form = CreateOptionsForm();
                ModOptions.SetGamePath("rome_2", @"C:\Games\Rome2\Rome2.exe");
                form.RefreshPlaythroughTabs();

                Assert.True(ButtonForTag(form, Rome2OnlyTag).Enabled);
                Assert.False(ButtonForTag(form, AttilaOnlyTag).Enabled); // Attila still unconfigured
            });
        }

        // ── TC-REFRESH-003: switching from Attila to Rome 2 toggles tab states ──

        [Fact]
        public void RefreshPlaythroughTabs_SwitchFromAttilaToRome2_TogglesTabStates()
        {
            RunOnSta(() =>
            {
                using var form = CreateOptionsForm();
                ModOptions.SetGamePath("attila", @"C:\Games\Attila\Attila.exe");
                form.RefreshPlaythroughTabs();
                Assert.True(ButtonForTag(form, AttilaOnlyTag).Enabled);
                Assert.False(ButtonForTag(form, Rome2OnlyTag).Enabled);

                ModOptions.SetGamePath("attila", string.Empty);
                ModOptions.SetGamePath("rome_2", @"C:\Games\Rome2\Rome2.exe");
                form.RefreshPlaythroughTabs();

                Assert.False(ButtonForTag(form, AttilaOnlyTag).Enabled);
                Assert.True(ButtonForTag(form, Rome2OnlyTag).Enabled);
            });
        }

        // ── Integration: ChangePathSettings triggers the refresh (TC-REFRESH-001/002) ──

        [Fact]
        public void ChangePathSettings_Attila_WritesPathsXmlAndRefreshesTabs()
        {
            RunOnSta(() =>
            {
                using var form = CreateOptionsForm();
                form.RefreshPlaythroughTabs();
                Assert.False(ButtonForTag(form, AttilaOnlyTag).Enabled);

                string path = @"C:\Games\Attila\Attila.exe";
                ModOptions.SetGamePath("attila", path);
                InvokeChangePathSettings(form, "TotalWarAttila", path);

                // Paths.xml persisted the new path...
                string pathsXml = File.ReadAllText(Path.Combine(_root, "settings", "Paths.xml"));
                Assert.Contains(path, pathsXml);
                // ...and the tabs were refreshed immediately (no dialog close/reopen).
                Assert.True(ButtonForTag(form, AttilaOnlyTag).Enabled);
            });
        }

        [Fact]
        public void ChangePathSettings_Rome2_WritesPathsXmlAndRefreshesTabs()
        {
            RunOnSta(() =>
            {
                using var form = CreateOptionsForm();
                form.RefreshPlaythroughTabs();
                Assert.False(ButtonForTag(form, Rome2OnlyTag).Enabled);

                string path = @"C:\Games\Rome2\Rome2.exe";
                ModOptions.SetGamePath("rome_2", path);
                InvokeChangePathSettings(form, "TotalWarRome2", path);

                string pathsXml = File.ReadAllText(Path.Combine(_root, "settings", "Paths.xml"));
                Assert.Contains(path, pathsXml);
                Assert.True(ButtonForTag(form, Rome2OnlyTag).Enabled);
            });
        }

        // ── Thread-safety: called from a non-UI thread, marshals via Invoke ──

        [Fact]
        public void RefreshPlaythroughTabs_FromNonUiThread_MarshalsToUiThreadAndCompletes()
        {
            OptionsForm? form = null;
            var ready = new ManualResetEventSlim(false);
            var done = new ManualResetEventSlim(false);
            Exception? uiError = null;

            var sta = new Thread(() =>
            {
                try
                {
                    Application.EnableVisualStyles();
                    form = new OptionsForm();
                    _ = form.Handle; // force handle creation on this STA thread
                    ready.Set();
                    Application.Run(); // pump messages so Control.Invoke can be serviced
                }
                catch (Exception ex) { uiError = ex; }
                finally { done.Set(); }
            });
            sta.SetApartmentState(ApartmentState.STA);
            sta.Start();
            Assert.True(ready.Wait(TimeSpan.FromSeconds(30)), "STA thread did not create the form");

            Exception? callError = null;
            var caller = new Thread(() =>
            {
                try { form!.RefreshPlaythroughTabs(); }
                catch (Exception ex) { callError = ex; }
            });
            caller.SetApartmentState(ApartmentState.MTA);
            caller.Start();
            caller.Join(TimeSpan.FromSeconds(30));

            // Stop the UI message loop.
            form!.BeginInvoke(new Action(Application.ExitThread));
            Assert.True(done.Wait(TimeSpan.FromSeconds(30)), "STA message loop did not exit");
            sta.Join();

            Assert.Null(callError);
            Assert.Null(uiError);
            Assert.NotNull(form);
            Assert.Equal(3, GetTabButtons(form!).Count);
            form.Dispose();
        }

        // ── TC-REFRESH-005: missing Paths.xml is handled gracefully ──

        [Fact]
        public void ChangePathSettings_MissingPathsXml_RecreatesFileAndRefreshes()
        {
            RunOnSta(() =>
            {
                using var form = CreateOptionsForm();
                string pathsFile = Path.Combine(_root, "settings", "Paths.xml");
                if (File.Exists(pathsFile)) File.Delete(pathsFile);

                string path = @"C:\Games\Attila\Attila.exe";
                ModOptions.SetGamePath("attila", path);
                // Must not throw even though Paths.xml was absent.
                InvokeChangePathSettings(form, "TotalWarAttila", path);

                Assert.True(File.Exists(pathsFile));
                Assert.Contains(path, File.ReadAllText(pathsFile));
                Assert.True(ButtonForTag(form, AttilaOnlyTag).Enabled);
            });
        }

        // ── TC-REFRESH-004: repeated refreshes never duplicate tabs ──

        [Fact]
        public void RefreshPlaythroughTabs_CalledRepeatedly_NeverDuplicatesTabs()
        {
            RunOnSta(() =>
            {
                using var form = CreateOptionsForm();
                form.RefreshPlaythroughTabs();
                form.RefreshPlaythroughTabs();
                form.RefreshPlaythroughTabs();

                var tabs = GetTabs(form);
                Assert.Equal(3, tabs.Count);
                var tags = tabs.Select(t => t.GetPlaythroughTag()).ToList();
                Assert.Equal(tags.Count, tags.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.Equal(3, GetTabButtons(form).Count);
            });
        }

        // ── Helpers ──

        private static void CreateMapperFolder(string gameSubDir, string folderName, string tag)
        {
            string dir = Path.Combine("unit_mappers", gameSubDir, folderName);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "tag.txt"), tag);
        }

        private static OptionsForm CreateOptionsForm()
        {
            var form = new OptionsForm();
            _ = form.Handle; // force handle creation on the current (STA) thread
            return form;
        }

        private static List<UC_UnitMapper> GetTabs(OptionsForm form)
        {
            var field = typeof(OptionsForm).GetField("_playthroughTabs", BindingFlags.NonPublic | BindingFlags.Instance);
            return (List<UC_UnitMapper>)field!.GetValue(form)!;
        }

        private static List<Button> GetTabButtons(OptionsForm form)
        {
            var field = typeof(OptionsForm).GetField("_playthroughTabButtons", BindingFlags.NonPublic | BindingFlags.Instance);
            return (List<Button>)field!.GetValue(form)!;
        }

        private static Button ButtonForTag(OptionsForm form, string tag)
        {
            var tabs = GetTabs(form);
            var buttons = GetTabButtons(form);
            int idx = tabs.FindIndex(t => t.GetPlaythroughTag().Equals(tag, StringComparison.OrdinalIgnoreCase));
            Assert.True(idx >= 0, $"No playthrough tab for tag '{tag}'");
            return buttons[idx];
        }

        private static void InvokeChangePathSettings(OptionsForm form, string gameNode, string path)
        {
            var method = typeof(OptionsForm).GetMethod("ChangePathSettings", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(method);
            method!.Invoke(form, new object[] { gameNode, path });
        }

        /// <summary>Runs the delegate on a dedicated STA thread (required for WinForms).</summary>
        private static void RunOnSta(Action action)
        {
            Exception? error = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) throw error;
        }
    }
}
