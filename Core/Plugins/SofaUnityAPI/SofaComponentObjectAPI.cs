using UnityEngine;
using System;
using System.Runtime.InteropServices;
using System.Collections;
using System.Collections.Generic;

namespace SofaUnityAPI
{
    /// <summary>
    /// Represents a SOFA component linked to a SofaComponentListener, allowing access to and monitoring of all data fields of the target component.
    /// Communicates with the native SofaPhysicsAPI.
    /// </summary>
    public class SofaComponentObjectAPI : SofaBaseObjectAPI
    {
        /// <summary>
        /// Creates an API wrapper for a SOFA component.
        /// </summary>
        /// <param name="simu">Pointer to the SOFA simulation context.</param>
        /// <param name="nameID">Unique identifier of the component.</param>
        /// <param name="parentName">Name of the parent node.</param>
        /// <param name="isRigid">Whether the object is rigid or deformable.</param>
        public SofaComponentObjectAPI(IntPtr simu, string nameID, string parentName, bool isRigid) : base(simu, nameID, parentName, isRigid)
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
                    Debug.LogError("SofaComponent::loadObject get3DObject method returns: " + SofaDefines.msg_error[res1]);
            }
        }

        public string loadAllData()
        {
            if (m_hasObject)
                return sofaPhysics3DObject_getDataFields(m_simu, m_name);
            else
                return "None";
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal", EntryPoint = "sofaComponentAPI_getDataFields", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
#else
        [DllImport("SofaVerseAPI", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
#endif
        public static extern string sofaPhysics3DObject_getDataFields(IntPtr obj, string name);
    }
}