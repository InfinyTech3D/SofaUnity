using System;
using UnityEngine;

namespace SofaUnityAPI
{
    static public class SofaUtils
    {
        static public string GetPluginFullPrefixPath()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Application.persistentDataPath + "/";

#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return Application.dataPath + (Application.isEditor
                ? "/SofaUnity/Core/Plugins/Native/Windows/x64/"
                : "/Plugins/x86_64/");

#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            return Application.dataPath + (Application.isEditor
                ? "/SofaUnity/Core/Plugins/Native/macOS/"
                : "/Plugins/x86_64/");

#elif UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX
            return Application.dataPath + (Application.isEditor
                ? "/SofaUnity/Core/Plugins/Native/Linux/x86_64/"
                : "/Plugins/x86_64/");

#elif UNITY_ANDROID
            return Application.persistentDataPath;

#else
            throw new System.PlatformNotSupportedException();
#endif
        }

        static public string GetNativePluginPath()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return "";

#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return Application.isEditor
                ? "/SofaUnity/Core/Plugins/Native/Windows/x64/"
                : "/Plugins/x86_64/";

#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            return "/SofaUnity/Core/Plugins/Native/macOS/";

#elif UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX
            return "/SofaUnity/Core/Plugins/Native/Linux/x86_64/";

#else
            return "";
#endif
        }

        static public string GetNativeBuildPath()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return "";

#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return "/Plugins/x86_64/";

#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            return "/SofaUnity/Core/Plugins/Native/macOS/";

#elif UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX
            return "/SofaUnity/Core/Plugins/Native/Linux/x86_64/";

#else
            return "";
#endif
        }

        static public string GetPluginFullName(string pluginName)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return "";

#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return pluginName + ".dll";

#elif UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX || UNITY_ANDROID
            return "lib" + pluginName + ".so";

#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            return "lib" + pluginName + ".dylib";

#else
            return "";
#endif
        }
    }
}