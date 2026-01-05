using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using YanickSenn.PackageBumper.Editor.Shared;

namespace YanickSenn.PackageBumper.Editor
{
    public class PackageBumperBulkWindow : EditorWindow
    {
        private List<PackageSelection> _packages = new List<PackageSelection>();
        private MultiColumnListView _listView;

        [MenuItem("Tools/Package Bumper/Bulk Actions")]
        public static void ShowWindow()
        {
            GetWindow<PackageBumperBulkWindow>("Package Bumper Bulk");
        }

        private void OnEnable()
        {
            RefreshPackages();
        }

        private void CreateGUI()
        {
            var root = rootVisualElement;

            var titleLabel = new Label("Package Bumper Bulk");
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.fontSize = 14;
            titleLabel.style.marginTop = 10;
            titleLabel.style.marginBottom = 10;
            titleLabel.style.marginLeft = 5;
            root.Add(titleLabel);

            var splitView = new TwoPaneSplitView(0, 250, TwoPaneSplitViewOrientation.Vertical);
            root.Add(splitView);

            var topPane = new VisualElement();
            topPane.style.flexGrow = 1;
            splitView.Add(topPane);

            _listView = new MultiColumnListView();
            _listView.itemsSource = _packages;
            _listView.selectionType = SelectionType.Multiple;
            _listView.style.flexGrow = 1;

            var selectionColumn = new Column { title = "", width = 30, maxWidth = 30, minWidth = 30 };
            selectionColumn.makeCell = () =>
            {
                var toggle = new Toggle();
                toggle.style.justifyContent = Justify.Center;
                toggle.style.alignItems = Align.Center;
                toggle.style.height = Length.Percent(100);
                return toggle;
            };
            selectionColumn.bindCell = (e, i) =>
            {
                var toggle = e as Toggle;
                toggle.SetEnabled(_packages[i].HasChanges);
                toggle.SetValueWithoutNotify(_packages[i].IsSelected);
                toggle.RegisterValueChangedCallback(evt => _packages[i].IsSelected = evt.newValue);
            };

            var nameColumn = new Column { title = "Package Name", width = 300, stretchable = true };
            nameColumn.makeCell = () =>
            {
                var label = new Label();
                label.style.unityTextAlign = TextAnchor.MiddleLeft;
                label.style.height = Length.Percent(100);
                return label;
            };
            nameColumn.bindCell = (e, i) =>
            {
                var label = e as Label;
                label.text = _packages[i].Name;
                label.style.color = _packages[i].HasChanges ? Color.yellow : Color.gray;
            };

            var versionColumn = new Column { title = "Version", width = 100 };
            versionColumn.makeCell = () =>
            {
                var label = new Label();
                label.style.unityTextAlign = TextAnchor.MiddleLeft;
                label.style.height = Length.Percent(100);
                return label;
            };
            versionColumn.bindCell = (e, i) =>
            {
                var label = e as Label;
                label.text = _packages[i].Version;
                label.style.color = _packages[i].HasChanges ? Color.yellow : Color.gray;
            };

            _listView.columns.Add(selectionColumn);
            _listView.columns.Add(nameColumn);
            _listView.columns.Add(versionColumn);

            topPane.Add(_listView);

            var bottomPane = new VisualElement();
            bottomPane.style.paddingLeft = 5;
            bottomPane.style.paddingRight = 5;
            bottomPane.style.paddingTop = 5;
            bottomPane.style.paddingBottom = 5;
            splitView.Add(bottomPane);

            var selectionButtonsContainer = new VisualElement();
            selectionButtonsContainer.style.flexDirection = FlexDirection.Row;
            selectionButtonsContainer.style.marginBottom = 10;

            var selectAllButton = new Button(() => {
                _packages.Where(p => p.HasChanges).ToList().ForEach(p => p.IsSelected = true);
                _listView.RefreshItems();
            }) { text = "Select All" };
            selectionButtonsContainer.Add(selectAllButton);

            var deselectAllButton = new Button(() => {
                _packages.ForEach(p => p.IsSelected = false);
                _listView.RefreshItems();
            }) { text = "Deselect All" };
            selectionButtonsContainer.Add(deselectAllButton);

            bottomPane.Add(selectionButtonsContainer);

            var buttonsContainer = new VisualElement();
            buttonsContainer.style.flexDirection = FlexDirection.Column;

            var refreshButton = new Button(() => RefreshPackages()) { text = "Refresh Packages" };
            refreshButton.style.marginBottom = 10;
            buttonsContainer.Add(refreshButton);

            var updateDepsButton = new Button(() => {
                if (EditorUtility.DisplayDialog("Confirm Bulk Action",
                    "Are you sure you want to update dependencies for ALL packages?",
                    "Yes, Update All",
                    "Cancel"))
                {
                    UpdateAllDependencies();
                }
            }) { text = "Update Dependencies (All)" };
            buttonsContainer.Add(updateDepsButton);

            var bumpPatchButton = new Button(() => {
                if (EditorUtility.DisplayDialog("Confirm Bulk Action",
                    "Are you sure you want to bump the patch version for SELECTED packages?",
                    "Yes, Bump Selected",
                    "Cancel"))
                {
                    BumpSelectedPatch();
                }
            }) { text = "Bump Patch (Selected)" };
            buttonsContainer.Add(bumpPatchButton);

            var releaseButton = new Button(() => {
                if (EditorUtility.DisplayDialog("Confirm Bulk Action",
                    "Are you sure you want to release SELECTED packages?",
                    "Yes, Release Selected",
                    "Cancel"))
                {
                    ReleaseSelected();
                }
            }) { text = "Release (Selected)" };
            buttonsContainer.Add(releaseButton);

            bottomPane.Add(buttonsContainer);
        }

        [UnityEditor.Callbacks.DidReloadScripts]
        private static void OnScriptsReloaded()
        {
            if (HasOpenInstances<PackageBumperBulkWindow>())
            {
                GetWindow<PackageBumperBulkWindow>().RefreshPackages();
            }
        }

        private void RefreshPackages()
        {
            var newPackages = new List<PackageSelection>();
            if (Directory.Exists("Packages"))
            {
                var packageDirectories = Directory.GetDirectories("Packages/", "com.*");
                foreach (var dir in packageDirectories)
                {
                    var packagePath = Path.GetFullPath(dir);
                    var packageName = Path.GetFileName(dir);
                    var version = GetPackageVersion(packagePath);
                    var gitStatus = RunGitCommandWithOutput("status --porcelain .", packagePath);
                    var hasChanges = !string.IsNullOrWhiteSpace(gitStatus);

                    newPackages.Add(new PackageSelection
                    {
                        Name = packageName,
                        Path = packagePath,
                        Version = version,
                        IsSelected = hasChanges,
                        HasChanges = hasChanges
                    });
                }
            }

            newPackages = newPackages.OrderBy(p => p.Name).ToList();
            
            _packages.Clear();
            _packages.AddRange(newPackages);
            
            _listView?.RefreshItems();
        }

        private void UpdateAllDependencies()
        {
            try
            {
                for (int i = 0; i < _packages.Count; i++)
                {
                    var package = _packages[i];
                    EditorUtility.DisplayProgressBar($"Processing {package.Name}", "Updating dependencies...", (float)i / _packages.Count);
                    UpdateDependencies(package.Path);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                RefreshPackages();
            }
        }

        private void BumpSelectedPatch()
        {
            var selectedPackages = _packages.Where(p => p.IsSelected).ToList();
            try
            {
                for (int i = 0; i < selectedPackages.Count; i++)
                {
                    var package = selectedPackages[i];
                    var currentVersion = GetPackageVersion(package.Path);

                    EditorUtility.DisplayProgressBar($"Processing {package.Name}", "Bumping patch version...", (float)i / selectedPackages.Count);
                    BumpVersion(package.Path, currentVersion, VersionComponent.Patch);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                RefreshPackages();
            }
        }

        private void ReleaseSelected()
        {
            var selectedPackages = _packages.Where(p => p.IsSelected).ToList();
            try
            {
                for (int i = 0; i < selectedPackages.Count; i++)
                {
                    var package = selectedPackages[i];
                    var currentVersion = GetPackageVersion(package.Path);

                    EditorUtility.DisplayProgressBar($"Processing {package.Name}", "Releasing...", (float)i / selectedPackages.Count);
                    Release(package.Path, currentVersion);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // Logic copied and adapted from PackageVersioningWindow

        private string GetPackageVersion(string packagePath)
        {
            var packageJsonPath = Path.Combine(packagePath, "package.json");
            if (!File.Exists(packageJsonPath)) return "0.0.0";
            var packageJson = File.ReadAllText(packageJsonPath);
            var packageInfo = JsonConvert.DeserializeObject<PackageJson>(packageJson);
            return packageInfo.version;
        }

        private void BumpVersion(string packagePath, string currentVersion, VersionComponent component)
        {
            var versionParts = currentVersion.Split('.').Select(int.Parse).ToArray();
            if (versionParts.Length != 3)
            {
                throw new ArgumentOutOfRangeException(
                    $"Expected 3 components (major, minor, patch) in package version but got {versionParts.Length} instead");
            }

            switch (component)
            {
                case VersionComponent.Major:
                    versionParts[0]++;
                    versionParts[1] = 0;
                    versionParts[2] = 0;
                    break;
                case VersionComponent.Minor:
                    versionParts[1]++;
                    versionParts[2] = 0;
                    break;
                case VersionComponent.Patch:
                    versionParts[2]++;
                    break;
            }

            var newVersion = string.Join(".", versionParts);
            SetPackageVersion(packagePath, newVersion);
        }

        private void SetPackageVersion(string packagePath, string newVersion)
        {
            var packageJsonPath = Path.Combine(packagePath, "package.json");
            if (!File.Exists(packageJsonPath)) return;
            var packageJson = File.ReadAllText(packageJsonPath);
            var packageInfo = JsonConvert.DeserializeObject<PackageJson>(packageJson);
            packageInfo.version = newVersion;
            var newPackageJson = JsonConvert.SerializeObject(packageInfo, Formatting.Indented);
            File.WriteAllText(packageJsonPath, newPackageJson);
        }

        private void UpdateDependencies(string packagePath)
        {
            var packageJsonPath = Path.Combine(packagePath, "package.json");
            if (!File.Exists(packageJsonPath)) return;

            var packageJsonText = File.ReadAllText(packageJsonPath);
            var packageInfo = JsonConvert.DeserializeObject<PackageJson>(packageJsonText);

            if (packageInfo.dependencies == null || packageInfo.dependencies.Count == 0)
            {
                Debug.Log($"{Path.GetFileName(packagePath)}: No dependencies found to update.");
                return;
            }

            bool changed = false;
            var keys = packageInfo.dependencies.Keys.ToList();
            foreach (var key in keys)
            {
                if (!key.StartsWith("com.yanicksenn")) continue;

                var value = packageInfo.dependencies[key];
                var parts = value.Split('#');
                if (parts.Length != 2) continue;

                var url = parts[0];
                var currentVersionStr = parts[1];

                try
                {
                    var latestVersion = GetLatestVersionFromGit(url);
                    if (latestVersion == null) continue;

                    if (IsNewer(latestVersion, currentVersionStr))
                    {
                        packageInfo.dependencies[key] = $"{url}#{latestVersion}";
                        Debug.Log($"{Path.GetFileName(packagePath)}: Updated {key} from {currentVersionStr} to {latestVersion}");
                        changed = true;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"{Path.GetFileName(packagePath)}: Failed to check updates for {key}: {e.Message}");
                }
            }

            if (changed)
            {
                var newPackageJson = JsonConvert.SerializeObject(packageInfo, Formatting.Indented);
                File.WriteAllText(packageJsonPath, newPackageJson);
                AssetDatabase.Refresh();
                Debug.Log($"{Path.GetFileName(packagePath)}: Dependencies updated successfully.");
            }
            else
            {
                Debug.Log($"{Path.GetFileName(packagePath)}: All com.yanicksenn dependencies are up to date.");
            }
        }

        private string GetLatestVersionFromGit(string url)
        {
            var output = RunGitCommandWithOutput($"ls-remote --tags {url}", ".");
            if (string.IsNullOrEmpty(output)) return null;

            var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Version maxVersion = null;

            foreach (var line in lines)
            {
                var parts = line.Split('\t');
                if (parts.Length < 2) continue;
                var refName = parts[1];

                if (!refName.StartsWith("refs/tags/")) continue;
                var tag = refName.Substring("refs/tags/".Length);

                if (tag.EndsWith("^{}")) continue;
                if (tag.StartsWith("v")) tag = tag.Substring(1);

                if (Version.TryParse(tag, out var v))
                {
                    if (maxVersion == null || v > maxVersion)
                    {
                        maxVersion = v;
                    }
                }
            }

            return maxVersion?.ToString(3);
        }

        private bool IsNewer(string latest, string current)
        {
            if (latest.StartsWith("v")) latest = latest.Substring(1);
            if (current.StartsWith("v")) current = current.Substring(1);

            if (Version.TryParse(latest, out var vLatest) && Version.TryParse(current, out var vCurrent))
            {
                return vLatest > vCurrent;
            }
            return false;
        }

        private void Release(string packagePath, string version)
        {
            try
            {
                var packageName = Path.GetFileName(packagePath);

                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Adding files to git...", 0.20f);
                RunGitCommand("add .", packagePath);

                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Committing changes...", 0.4f);
                RunGitCommand($"commit -m \"chore(release): {version}\"", packagePath);

                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Tagging release...", 0.6f);
                RunGitCommand($"tag -a {version} -m \"chore(release): {version}\"", packagePath);

                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Pushing code to remote...", 0.8f);
                RunGitCommand("push origin main", packagePath);

                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Pushing tags to remote...", 1.0f);
                RunGitCommand($"push origin \"{version}\"", packagePath);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private void RunGitCommand(string command, string workingDirectory)
        {
            var output = RunGitCommandWithOutput(command, workingDirectory);
            if (output != null)
            {
                Debug.Log($"Git command successful: {command}\n{output}");
            }
        }

        private string RunGitCommandWithOutput(string command, string workingDirectory)
        {
            var process = new System.Diagnostics.Process
            {
                StartInfo =
                {
                    FileName = "git",
                    Arguments = command,
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode != 0)
            {
                Debug.LogError($"Error running git command: {command}\n{error}");
                return null;
            }
            return output;
        }

        private class PackageSelection
        {
            public string Name;
            public string Path;
            public string Version;
            public bool IsSelected;
            public bool HasChanges;
        }

        private enum VersionComponent
        {
            Major,
            Minor,
            Patch
        }
    }
}
