using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SofaUnity
{
    /// <summary>
    /// Shared helpers for preparing and resolving SOFA scene packages for WebGL.
    /// </summary>
    public static class SofaWebGLUtils
    {
        // The serialized SceneFileManager filename is the package key on every platform.
        public static string GetWebGLRelativeScenePath(string filename)
        {
            if (string.IsNullOrWhiteSpace(filename))
                throw new ArgumentException("No SOFA scene is assigned.");

            string relative = filename.Replace('\\', '/');
            // SceneFileManager normally stores a path relative to Assets.
            relative = relative.TrimStart('/');
            while (relative.Contains("//"))
                relative = relative.Replace("//", "/");
            if (relative.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                relative = relative.Substring(7);

            ValidateWebGLRelativePath(relative);
            return relative;
        }

        public static void ValidateWebGLRelativePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.IndexOf(':') >= 0 ||
                path.IndexOf('\\') >= 0 || path.IndexOf('\r') >= 0 || path.IndexOf('\n') >= 0)
                throw new ArgumentException("Invalid package path: " + path);

            foreach (string part in path.Split('/'))
                if (part.Length == 0 || part == "." || part == "..")
                    throw new ArgumentException("Invalid package path: " + path);
        }

        public static string GetWebGLPackageResourcePath(string relativeScene)
        {
            ValidateWebGLRelativePath(relativeScene);
            return "SofaWebGLScenes/" + relativeScene;
        }

        // Resolve paths within the extracted package only.
        private static string ResolveWebGLAssetPath(string value, string baseDirectory, string packageRoot)
        {
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith("@") ||
                value.Contains("://") || value.IndexOf(':') >= 0)
                return null;

            string path = value.Replace('\\', '/');
            string absolute = Path.GetFullPath(
                Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path))
                .Replace('\\', '/');

            return absolute.StartsWith(packageRoot, StringComparison.Ordinal) &&
                   File.Exists(absolute) ? absolute : null;
        }

        // InfinyPrefabs JSON uses filename properties for its mesh references.
        // Preserve the rest of the JSON, including transforms, mass and FEM parameters.
        private static void ResolveWebGLPrefabJson(string configPath, string sceneDirectory, string packageRoot)
        {
            string json = File.ReadAllText(configPath);
            string configDirectory = Path.GetDirectoryName(configPath);
            int count = 0;

            // Match a complete JSON string value (including escaped characters).
            const string pattern = @"(?<prefix>""filename""\s*:\s*"")(?<path>(?:\\.|[^""\\])*)""";

            string rewritten = System.Text.RegularExpressions.Regex.Replace(json, pattern, match =>
            {
                string raw = match.Groups["path"].Value;
                // The patient configurations use ordinary paths. Also support
                // JSON-escaped slashes and backslashes, but reject other escapes.
                string value = System.Text.RegularExpressions.Regex.Replace(
                    raw, @"\\(?:/|\\)", "/");
                if (value.Contains("\\"))
                    throw new NotSupportedException("Unsupported escaped JSON filename: " + raw);

                if (string.IsNullOrWhiteSpace(value) || value.StartsWith("@"))
                    return match.Value;

                string absolute = ResolveWebGLAssetPath(value, sceneDirectory, packageRoot)
                    ?? ResolveWebGLAssetPath(value, configDirectory, packageRoot);

                if (absolute == null)
                    throw new FileNotFoundException("Missing packaged prefab mesh: " + value +
                        " (config: " + configPath + ")");

                count++;
                string escaped = absolute.Replace("\\", "\\\\").Replace("\"", "\\\"");
                return match.Groups["prefix"].Value + escaped + "\"";
            });

            File.WriteAllText(configPath, rewritten, new System.Text.UTF8Encoding(false));
            Debug.Log("[SOFA WebGL] Resolved " + count + " prefab mesh paths in " + configPath);
        }

        // Rewrite XML references and referenced JSON files in the extracted copy.
        public static void ResolveWebGLMeshPaths(string scenePath, string packageDirectory)
        {
            string sceneDirectory = Path.GetDirectoryName(scenePath);
            string packageRoot = Path.GetFullPath(packageDirectory).Replace('\\', '/').TrimEnd('/') + "/";
            var xml = new System.Xml.XmlDocument
            {
                PreserveWhitespace = true,
                XmlResolver = null
            };

            using (var reader = System.Xml.XmlReader.Create(scenePath,
                new System.Xml.XmlReaderSettings
                {
                    DtdProcessing = System.Xml.DtdProcessing.Prohibit,
                    XmlResolver = null
                }))
            {
                xml.Load(reader);
            }

            int resolved = 0;
            var configs = new HashSet<string>(StringComparer.Ordinal);
            foreach (System.Xml.XmlAttribute attribute in
                xml.SelectNodes("//@filename | //@fileTopology | //SceneConfig/@configFile | //@fileCompliance"))
            {
                string value = attribute.Value.Trim();
                if (string.IsNullOrEmpty(value) || value.StartsWith("@"))
                    continue;

                bool required = attribute.Name == "configFile" || attribute.Name == "fileCompliance";
                string absolute = ResolveWebGLAssetPath(value, sceneDirectory, packageRoot);

                if (absolute == null)
                {
                    if (required)
                        throw new FileNotFoundException("Missing packaged " + attribute.Name + ": " + value);

                    Debug.LogWarning("[SOFA WebGL] Unresolved scene asset: " + value);
                    continue;
                }

                attribute.Value = absolute;
                resolved++;

                if (attribute.Name == "configFile" &&
                    string.Equals(Path.GetExtension(absolute), ".json", StringComparison.OrdinalIgnoreCase))
                    configs.Add(absolute);
            }

            foreach (string config in configs)
                ResolveWebGLPrefabJson(config, sceneDirectory, packageRoot);

            if (resolved > 0)
                xml.Save(scenePath);

            Debug.Log("[SOFA WebGL] Resolved " + resolved + " scene asset paths.");
        }
    }
}
