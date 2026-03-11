using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using YanickSenn.PackageBumper.Editor.Shared;

namespace YanickSenn.PackageBumper.Editor
{
    public static class UpdateManifestVersions
    {
        [MenuItem("Tools/Package Bumper/Update Manifest Versions")]
        public static void UpdateVersions()
        {
            var manifestPath = Path.GetFullPath("Packages/manifest.json");
            if (!File.Exists(manifestPath))
            {
                Debug.LogError($"Manifest not found at {manifestPath}");
                return;
            }

            var manifestJsonText = File.ReadAllText(manifestPath);
            JObject manifestObject;
            try
            {
                manifestObject = JObject.Parse(manifestJsonText);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to parse manifest.json: {e.Message}");
                return;
            }

            var dependencies = manifestObject["dependencies"] as JObject;
            if (dependencies == null)
            {
                Debug.LogWarning("No dependencies found in manifest.json");
                return;
            }

            var packages = Directory.GetDirectories("Packages/", "com.*");
            bool changed = false;

            foreach (var packageDir in packages)
            {
                var packageName = Path.GetFileName(packageDir);
                var packageJsonPath = Path.Combine(packageDir, "package.json");

                if (!File.Exists(packageJsonPath)) continue;

                var packageJsonText = File.ReadAllText(packageJsonPath);
                PackageJson packageInfo = null;
                try
                {
                    packageInfo = JsonConvert.DeserializeObject<PackageJson>(packageJsonText);
                }
                catch
                {
                    // Ignore parsing errors for individual packages
                }

                if (packageInfo == null || string.IsNullOrEmpty(packageInfo.version)) continue;

                var packageVersion = packageInfo.version;

                if (dependencies.TryGetValue(packageName, out var dependencyToken))
                {
                    var currentValue = dependencyToken.ToString();
                    var newValue = UpdateDependencyVersion(currentValue, packageVersion);

                    if (currentValue != newValue)
                    {
                        dependencies[packageName] = newValue;
                        changed = true;
                        Debug.Log($"Updated manifest version for {packageName} from {currentValue} to {newValue}");
                    }
                }
            }

            if (changed)
            {
                var newManifestJson = manifestObject.ToString(Formatting.Indented);
                File.WriteAllText(manifestPath, newManifestJson);
                AssetDatabase.Refresh();
                Debug.Log("Successfully updated manifest.json with embedded package versions.");
            }
            else
            {
                Debug.Log("All embedded package versions in manifest.json are already up to date.");
            }
        }

        private static string UpdateDependencyVersion(string dependencyValue, string newVersion)
        {
            if (dependencyValue.Contains("#"))
            {
                var parts = dependencyValue.Split('#');
                return $"{parts[0]}#{newVersion}";
            }
            if (dependencyValue.StartsWith("file:"))
            {
                return dependencyValue;
            }
            if (dependencyValue.StartsWith("https://") || dependencyValue.StartsWith("http://") || dependencyValue.StartsWith("git://") || dependencyValue.StartsWith("git+"))
            {
                return $"{dependencyValue}#{newVersion}";
            }
            return newVersion;
        }
    }
}