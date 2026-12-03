using UnityEngine;
using System;
using System.Runtime.InteropServices;
using System.Collections;
using System.Collections.Generic;

namespace SofaUnityAPI
{
    public class SofaComponentObjectAPI : SofaBaseObjectAPI
    {
        public SofaComponentObjectAPI(
            IntPtr simu, string nameID,
            string parentName, bool isRigid)
            : base(simu, nameID, parentName, isRigid)
        {
        }

        public override void loadObject()
        {
            if (m_hasObject == false)
            {
                int res1 = -1;

                if (res1 == 0)
                    m_hasObject = true;
                else
                    Debug.LogError(
                        "SofaComponent::loadObject get3DObject method returns: "
                        + SofaDefines.msg_error[res1]);
            }
        }

        public string loadAllData()
        {
            if (m_hasObject)
                return sofaPhysics3DObject_getDataFields(
                    m_simu, m_name);
            else
                return "None";
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal",
            EntryPoint = "sofaComponentAPI_getDataFields",
            CharSet = CharSet.Ansi,
            CallingConvention = CallingConvention.Cdecl)]
#else
        [DllImport("SofaVerseAPI",
            CharSet = CharSet.Ansi,
            CallingConvention = CallingConvention.StdCall)]
#endif
        public static extern string sofaPhysics3DObject_getDataFields(
            IntPtr obj, string name);
    }
}