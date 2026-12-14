using System;
using UnityEngine;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace SofaUnityAPI
{
    public class SofaGraphicAPI : IDisposable
    {
        public void Dispose()
        {
        }

#if UNITY_WEBGL && !UNITY_EDITOR

        public static int AddRenderEvent_SetTexture(
            IntPtr simuContext, IntPtr texture, int w, int h)
        {
            Debug.LogWarning("Native texture rendering is unsupported on WebGL.");
            return -1;
        }

        public static int AddRenderEvent_SetPluginTexture(
            IntPtr simuContext, IntPtr texture, int w, int h,
            string objectName)
        {
            Debug.LogWarning("Plugin texture rendering is unsupported on WebGL.");
            return -1;
        }

        public static int AddRenderEvent_SetVirtualXRayTexture(
            IntPtr simuContext, IntPtr texture, int w, int h,
            string objectName, int graphicsType)
        {
            Debug.LogWarning("VirtualXRay is unsupported on WebGL.");
            return -1;
        }

        public static int AddRenderEvent_SetImagingUSTexture(
            IntPtr simuContext, IntPtr texture, int w, int h,
            string objectName, int graphicsType)
        {
            Debug.LogWarning("ImagingUS is unsupported on WebGL.");
            return -1;
        }

        public static void clearUp(IntPtr simuContext)
        {
        }

        public static IntPtr getRenderEventFunc()
        {
            throw new NotSupportedException(
                "Native render events are unsupported on WebGL."
            );
        }

#else

        [DllImport("SofaVerseAPI")]
        public static extern int AddRenderEvent_SetTexture(
            IntPtr simuContext, IntPtr texture, int w, int h);

        [DllImport("SofaVerseAPI")]
        public static extern int AddRenderEvent_SetPluginTexture(
            IntPtr simuContext, IntPtr texture, int w, int h,
            string objectName);

        [DllImport("VirtualXRay")]
        public static extern int AddRenderEvent_SetVirtualXRayTexture(
            IntPtr simuContext, IntPtr texture, int w, int h,
            string objectName, int graphicsType);

        [DllImport("ImagingUS")]
        public static extern int AddRenderEvent_SetImagingUSTexture(
            IntPtr simuContext, IntPtr texture, int w, int h,
            string objectName, int graphicsType);

        [DllImport("SofaVerseAPI")]
        public static extern void clearUp(IntPtr simuContext);

        [DllImport("SofaVerseAPI")]
        public static extern IntPtr getRenderEventFunc();

#endif
    }
}