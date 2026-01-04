using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using YanickSenn.PackageBumper.Editor.Shared;

namespace YanickSenn.PackageBumper.Editor
{
    public class PackageVersioningWindow : EditorWindow {
        private string[] _packages;
        private int _selectedPackageIndex;
        private string _selectedPackagePath;
        private string _version;
        private string _originalVersion;

        [MenuItem("Tools/Package Bumper/Bump & Release Version")]
        public static void ShowWindow() {
            GetWindow<PackageVersioningWindow>("Bump Package Version");
        }

        private void OnEnable() {
            _packages = Directory.GetDirectories("Packages/", "com.*")
                .Select(Path.GetFileName)
                .ToArray();

            if (_packages.Length > 0) {
                SelectPackage(0);
            }
        }

        private void OnGUI() {
            if (_packages.Length == 0) {
                EditorGUILayout.HelpBox("No packages found.", MessageType.Warning);
                return;
            }

            var newSelectedPackage = EditorGUILayout.Popup("Package", _selectedPackageIndex, _packages);
            if (newSelectedPackage != _selectedPackageIndex) {
                SelectPackage(newSelectedPackage);
            }

            EditorGUILayout.LabelField("Version", _version);

            if (GUILayout.Button("Bump Major")) {
                BumpVersion(VersionComponent.Major);
            }

            if (GUILayout.Button("Bump Minor")) {
                BumpVersion(VersionComponent.Minor);
            }

            if (GUILayout.Button("Bump Patch")) {
                BumpVersion(VersionComponent.Patch);
            }

            GUI.enabled = _version != _originalVersion;
            if (GUILayout.Button("Release")) {
                if (EditorUtility.DisplayDialog("Confirm Release", 
                    $"Are you sure you want to release version {_version} for package {_packages[_selectedPackageIndex]}?", 
                    "Release", 
                    "Cancel"))
                {
                    Release();
                }
            }
            GUI.enabled = true;

            EditorGUILayout.Space();
            if (GUILayout.Button("Update Dependencies")) {
                UpdateDependencies(_selectedPackagePath);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Bulk Actions", EditorStyles.boldLabel);

            if (GUILayout.Button("Bump Patch & Release All")) {
                if (EditorUtility.DisplayDialog("Confirm Bulk Action", 
                    "Are you sure you want to bump the patch version and release ALL packages?", 
                    "Yes, Bump & Release All", 
                    "Cancel"))
                {
                    BumpPatchAndReleaseAll();
                }
            }

            if (GUILayout.Button("Update Deps, Bump Patch & Release All")) {
                if (EditorUtility.DisplayDialog("Confirm Bulk Action", 
                    "Are you sure you want to update dependencies, bump patch version, and release ALL packages?", 
                    "Yes, Do It All", 
                    "Cancel"))
                {
                    UpdateDepsBumpPatchAndReleaseAll();
                }
            }
        }

        private void SelectPackage(int index) {
            _selectedPackageIndex = index;
            _selectedPackagePath = Path.GetFullPath("Packages/" + _packages[index]);
            _version = GetPackageVersion(_selectedPackagePath);
            _originalVersion = _version;
        }

        private string GetPackageVersion(string packagePath) {
            var packageJsonPath = Path.Combine(packagePath, "package.json");
            if (!File.Exists(packageJsonPath)) return "0.0.0";
            var packageJson = File.ReadAllText(packageJsonPath);
            var packageInfo = JsonConvert.DeserializeObject<PackageJson>(packageJson);
            return packageInfo.version;
        }

        private void BumpVersion(VersionComponent component) {
            _version = BumpVersion(_selectedPackagePath, _version, component);
        }

        private string BumpVersion(string packagePath, string currentVersion, VersionComponent component) {
            var versionParts = currentVersion.Split('.').Select(int.Parse).ToArray();
            if (versionParts.Length != 3) {
                throw new ArgumentOutOfRangeException(
                    $"Expected 3 components (major, minor, patch) in package version but got {versionParts.Length} instead");
            }

            switch (component) {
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
            return newVersion;
        }

        private void SetPackageVersion(string packagePath, string newVersion) {
            var packageJsonPath = Path.Combine(packagePath, "package.json");
            if (!File.Exists(packageJsonPath)) return;
            var packageJson = File.ReadAllText(packageJsonPath);
            var packageInfo = JsonConvert.DeserializeObject<PackageJson>(packageJson);
            packageInfo.version = newVersion;
            var newPackageJson = JsonConvert.SerializeObject(packageInfo, Formatting.Indented);
            File.WriteAllText(packageJsonPath, newPackageJson);
        }

        private void BumpPatchAndReleaseAll() {
            try {
                for (int i = 0; i < _packages.Length; i++) {
                    var packageName = _packages[i];
                    var packagePath = Path.GetFullPath("Packages/" + packageName);
                    var currentVersion = GetPackageVersion(packagePath);

                    EditorUtility.DisplayProgressBar($"Processing {packageName}", "Bumping patch version...", (float)i / _packages.Length);
                    var newVersion = BumpVersion(packagePath, currentVersion, VersionComponent.Patch);
                    
                    Release(packagePath, newVersion);
                }
            } finally {
                EditorUtility.ClearProgressBar();
                // Refresh the current selection if it was one of the modified packages
                SelectPackage(_selectedPackageIndex); 
            }
        }

        private void UpdateDepsBumpPatchAndReleaseAll() {
            try {
                for (int i = 0; i < _packages.Length; i++) {
                    var packageName = _packages[i];
                    var packagePath = Path.GetFullPath("Packages/" + packageName);

                    EditorUtility.DisplayProgressBar($"Processing {packageName}", "Updating dependencies...", (float)i / _packages.Length);
                    UpdateDependencies(packagePath);

                    var currentVersion = GetPackageVersion(packagePath);
                    EditorUtility.DisplayProgressBar($"Processing {packageName}", "Bumping patch version...", (float)i / _packages.Length);
                    var newVersion = BumpVersion(packagePath, currentVersion, VersionComponent.Patch);

                    Release(packagePath, newVersion);
                }
            } finally {
                EditorUtility.ClearProgressBar();
                // Refresh the current selection if it was one of the modified packages
                SelectPackage(_selectedPackageIndex);
            }
        }

        private void UpdateDependencies() {
            UpdateDependencies(_selectedPackagePath);
        }

        private void UpdateDependencies(string packagePath) {
            var packageJsonPath = Path.Combine(packagePath, "package.json");
            if (!File.Exists(packageJsonPath)) return;

            var packageJsonText = File.ReadAllText(packageJsonPath);
            var packageInfo = JsonConvert.DeserializeObject<PackageJson>(packageJsonText);

            if (packageInfo.dependencies == null || packageInfo.dependencies.Count == 0) {
                Debug.Log($"No dependencies found to update for {Path.GetFileName(packagePath)}.");
                return;
            }

            bool changed = false;
            var keys = packageInfo.dependencies.Keys.ToList(); 
            foreach (var key in keys) {
                if (!key.StartsWith("com.yanicksenn")) continue;

                var value = packageInfo.dependencies[key];
                var parts = value.Split('#');
                if (parts.Length != 2) continue; 

                var url = parts[0];
                var currentVersionStr = parts[1];

                try {
                    var latestVersion = GetLatestVersionFromGit(url);
                    if (latestVersion == null) continue;

                    if (IsNewer(latestVersion, currentVersionStr)) {
                        packageInfo.dependencies[key] = $"{url}#{latestVersion}";
                        Debug.Log($"Updated {key} from {currentVersionStr} to {latestVersion}");
                        changed = true;
                    }
                } catch (Exception e) {
                    Debug.LogWarning($"Failed to check updates for {key}: {e.Message}");
                }
            }

            if (changed) {
                var newPackageJson = JsonConvert.SerializeObject(packageInfo, Formatting.Indented);
                File.WriteAllText(packageJsonPath, newPackageJson);
                AssetDatabase.Refresh();
                Debug.Log($"Dependencies updated successfully for {Path.GetFileName(packagePath)}.");
            } else {
                Debug.Log($"All com.yanicksenn dependencies are up to date for {Path.GetFileName(packagePath)}.");
            }
        }

        private string GetLatestVersionFromGit(string url) {
            var output = RunGitCommandWithOutput($"ls-remote --tags {url}", ".");
            if (string.IsNullOrEmpty(output)) return null;

            var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Version maxVersion = null;

            foreach (var line in lines) {
                var parts = line.Split('\t');
                if (parts.Length < 2) continue;
                var refName = parts[1];

                if (!refName.StartsWith("refs/tags/")) continue;
                var tag = refName.Substring("refs/tags/".Length);

                if (tag.EndsWith("^{}")) continue; 
                if (tag.StartsWith("v")) tag = tag.Substring(1);

                if (Version.TryParse(tag, out var v)) {
                    if (maxVersion == null || v > maxVersion) {
                        maxVersion = v;
                    }
                }
            }

            return maxVersion?.ToString(3); // Ensure x.y.z format
        }

        private bool IsNewer(string latest, string current) {
            if (latest.StartsWith("v")) latest = latest.Substring(1);
            if (current.StartsWith("v")) current = current.Substring(1);

            if (Version.TryParse(latest, out var vLatest) && Version.TryParse(current, out var vCurrent)) {
                return vLatest > vCurrent;
            }
            return false;
        }

        private void Release() {
            Release(_selectedPackagePath, _version);
        }

        private void Release(string packagePath, string version) {
            try {
                var packageName = Path.GetFileName(packagePath);
                // Adjust progress bar logic if called from a loop, or just show indeterminate/simple status here
                // Note: If called from bulk methods, this might flicker or override the bulk progress bar.
                // However, for single release it's fine. For bulk, we might want to suppress these or make them more generic.
                // For simplicity, we'll keep them but be aware they might be rapid in bulk.
                
                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Adding files to git...", 0.20f);
                RunGitCommand($"add .", packagePath);

                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Committing changes...", 0.4f);
                RunGitCommand($"commit -m \"chore(release): {version}\"", packagePath);

                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Tagging release...", 0.6f);
                RunGitCommand($"tag -a {version} -m \"chore(release): {version}\"", packagePath);

                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Pushing code to remote...", 0.8f);
                RunGitCommand("push origin main", packagePath);
                
                EditorUtility.DisplayProgressBar($"Releasing {packageName}", "Pushing tags to remote...", 1.0f);
                RunGitCommand($"push origin \"{version}\"", packagePath);
            }
            finally {
                EditorUtility.ClearProgressBar();
            }
        }

        private void RunGitCommand(string command, string workingDirectory) {
            var output = RunGitCommandWithOutput(command, workingDirectory);
            if (output != null) {
                Debug.Log($"Git command successful: {command}\n{output}");
            }
        }

        private string RunGitCommandWithOutput(string command, string workingDirectory) {
            var process = new System.Diagnostics.Process {
                StartInfo = {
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

            if (process.ExitCode != 0) {
                Debug.LogError($"Error running git command: {command}\n{error}");
                return null;
            }
            return output;
        }


        private enum VersionComponent {
            Major,
            Minor,
            Patch
        }
    }
}
