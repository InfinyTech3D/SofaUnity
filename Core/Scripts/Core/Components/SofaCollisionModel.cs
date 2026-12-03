using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SofaUnity
{
    /// <summary>
    /// Specific class describing a Sofa collision component 
    /// Only SphereCollisionModel and TriangleCollisionModel are handle yet
    /// </summary>
    public class SofaCollisionModel : SofaBaseComponent
    {
        ////////////////////////////////////////////
        //////   SofaCollisionModel members    /////
        ////////////////////////////////////////////

        /// Pointer to the SofaMesh this FEM is related to.
        private SofaMesh m_sofaMesh = null;

        /// Option to show/hide collision objects
        [SerializeField]
        protected bool m_drawCollision = false;

        /// Bool to store the info is this collision mesh has been init.
        protected bool m_collisionVisuInit = false;

        /// Bool to store the info if collision was enabled or not.
        private bool m_oldStatus = false;

        /// List of Gameobject representing the collision elements
        [SerializeField]
        private List<GameObject> m_collisionElement = null;

        private SofaBoolData m_isCollisionActive = null;

        [SerializeField] protected Material m_collisionMaterial = null;
        [SerializeField] protected Color m_collisionColor = new Color(1.0f, 1.0f, 0.6f, 0.35f);//Light yellow



        ////////////////////////////////////////////
        //////   SofaCollisionModel accessors  /////
        ////////////////////////////////////////////

        /// Getter / setter to draw the collision objects, will call either \sa ShowCollisionElements() or \sa HideCollisionElements()
        public bool DrawCollision
        {
            get { return m_drawCollision; }
            set
            {
                if (m_drawCollision != value)
                {
                    m_drawCollision = value;
                    if (m_drawCollision)
                        ShowCollisionElements();
                    else
                        HideCollisionElements();
                }
            }
        }

        public bool ActivateCollision
        {
            get {
                if (m_isCollisionActive != null)
                    return m_isCollisionActive.Value;
                else
                    return false;
            }
            set
            {
                if (m_isCollisionActive != null)
                {
                    m_isCollisionActive.Value = value;
                }
                else
                    Debug.LogWarning("Can't ActivateCollision as m_isCollisionActive is not set.");
            }
        }



        ////////////////////////////////////////////
        //////     SofaCollisionModel API      /////
        ////////////////////////////////////////////

        /// Method called by @sa SofaBaseComponent::Start() method. to add more init steps
        protected override void Init_impl()
        {
            if (m_sofaMesh == null && m_ownerNode != null)
            {
                m_sofaMesh = m_ownerNode.GetSofaMesh();
                if (m_sofaMesh == null)
                    m_sofaMesh = m_ownerNode.FindSofaMesh();

                if (m_sofaMesh && m_drawCollision)
                {
                    CreateCollisionElements();
                }
            }

            if (m_isCollisionActive == null && m_dataArchiver != null)
            {
                m_isCollisionActive = m_dataArchiver.GetSofaBoolData("active");

                if (m_isCollisionActive == null)
                {
                    Debug.LogWarning("GetSofaBoolData named 'active' failed.");
                }
            }

            //setup material
            GetCollisionMaterial();
        }


        /// Method called by @sa SofaBaseComponent::Create_impl() method. To specify specific types of components
        protected override void FillPossibleTypes()
        {
            //SofaLog("FillPossibleTypes SofaCollisionModel");
        }


        /// Method called by @sa Update() method.
        protected override void Update_impl()
        {
            if (m_drawCollision && m_collisionVisuInit == false)
            {
                CreateCollisionElements();
            }

            if (!m_collisionVisuInit || m_sofaMesh == null)
                return;


            if (m_drawCollision != m_oldStatus)
            {
                m_oldStatus = m_drawCollision;
                if (m_drawCollision)
                {
                    m_sofaMesh.AddListener();
                    UpdateCollisionElements();
                    ShowCollisionElements();
                    return;
                }
                else
                {
                    m_sofaMesh.RemoveListener();
                    HideCollisionElements();
                }
            }

            if (m_drawCollision)
            {
                UpdateCollisionElements();
            }
        }



        ////////////////////////////////////////////
        ////// SofaCollisionModel internal API /////
        ////////////////////////////////////////////

        /// Method called to create the collision element will redirect to specialised method according to the type of collision element
        protected void CreateCollisionElements()
        {
            if (m_sofaMesh == null && m_ownerNode != null)
                m_sofaMesh = m_ownerNode.FindSofaMesh();
            if (m_sofaMesh == null)
                return;

            GetCollisionMaterial();
            if (this.m_componentType == "SphereCollisionModel")
            {
                CreateSphereCollisionModel(0.0f);
            }
            else if (this.m_componentType == "TriangleCollisionModel")
            {
                CreateTriangleCollisionModel();
            }
            else if (this.m_componentType == "PointCollisionModel")
            {
                CreateSphereCollisionModel(0.01f);
            }
        }


        /// Specialized method to create the triangle collision elements
        protected void CreateSphereCollisionModel(float fixedRadius)
        {
            if (m_collisionElement != null)
            {
                if (m_collisionElement.Count != m_sofaMesh.NbVertices())
                {
                    //Debug.LogError("SphereCollisionModel, not the same number of spheres as the mesh vertices count: " + m_collisionElement.Count + " vs " + m_sofaMesh.NbVertices());
                    foreach (GameObject oldSphere in m_collisionElement)
                        if (oldSphere != null)
                        {
                            if (Application.isPlaying) Destroy(oldSphere);
                            else DestroyImmediate(oldSphere);
                        }
                    m_collisionElement = null;
                }
                else
                {
                    m_collisionVisuInit = true;
                    return;
                }
            }

            int nbrSpheres = m_sofaMesh.NbVertices();
            m_collisionElement = new List<GameObject>();

            // get sphere radius
            float radius = 1.0f;
            if (fixedRadius == 0.0f)
            {
                SofaDoubleData datad = this.m_dataArchiver.GetSofaDoubleData("radius");
                if (datad != null)
                    radius = datad.Value;
                else
                {
                    SofaFloatData dataf = this.m_dataArchiver.GetSofaFloatData("radius");
                    if (dataf != null)
                        radius = dataf.Value;
                }
            }
            else
                radius = fixedRadius;

            Vector3 scaleRadius = new Vector3(radius * 2, radius * 2, radius * 2);

            for (int i = 0; i < nbrSpheres; i++)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                // SOFA owns collision physics. This GameObject is only a visualization.
                GameObject sphere = new GameObject("SphereCollision_" + i);
                sphere.AddComponent<MeshFilter>().sharedMesh = GetWebGLSphereMesh();
                sphere.AddComponent<MeshRenderer>();
#else
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = "SphereCollision_" + i;
#endif
                sphere.transform.SetParent(this.transform, false);
                sphere.transform.localPosition = m_sofaMesh.GetPosition(i);
                sphere.transform.localScale = scaleRadius;
                sphere.GetComponent<MeshRenderer>().sharedMaterial = m_collisionMaterial;
                m_collisionElement.Add(sphere);
            }

            m_collisionVisuInit = true;
        }


#if UNITY_WEBGL && !UNITY_EDITOR
        private static Mesh s_webGLSphereMesh;

        // Shared unit-diameter sphere, without a Unity SphereCollider.
        private static Mesh GetWebGLSphereMesh()
        {
            if (s_webGLSphereMesh != null)
                return s_webGLSphereMesh;

            const int rings = 8;
            const int segments = 12;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring <= rings; ring++)
            {
                float theta = Mathf.PI * ring / rings;
                for (int segment = 0; segment <= segments; segment++)
                {
                    float phi = 2f * Mathf.PI * segment / segments;
                    Vector3 n = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi),
                        Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                    vertices.Add(n * 0.5f);
                    normals.Add(n);
                }
            }
            for (int ring = 0; ring < rings; ring++)
            {
                for (int segment = 0; segment < segments; segment++)
                {
                    int a = ring * (segments + 1) + segment;
                    int b = a + segments + 1;
                    if (ring != 0)
                    {
                        triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    }
                    if (ring != rings - 1)
                    {
                        triangles.Add(a + 1); triangles.Add(b + 1); triangles.Add(b);
                    }
                }
            }
            s_webGLSphereMesh = new Mesh { name = "SOFA WebGL Collision Sphere" };
            s_webGLSphereMesh.SetVertices(vertices);
            s_webGLSphereMesh.SetNormals(normals);
            s_webGLSphereMesh.SetTriangles(triangles, 0);
            s_webGLSphereMesh.RecalculateBounds();
            return s_webGLSphereMesh;
        }
#endif

        /// Specialized method to create the triangle collision elements
        protected void CreateTriangleCollisionModel()
        {
            if (m_collisionElement != null)
            {
                if (m_collisionElement.Count == 0)
                {
                    m_collisionElement = null;
                }
                else
                {
                    m_collisionVisuInit = true;
                    return;
                }
            }

            if (m_sofaMesh.SofaMeshTopology == null || m_sofaMesh.SofaMeshTopology.m_mesh == null)
                return;

            GameObject triangulation = new GameObject("TriangleCollision");
            triangulation.transform.SetParent(this.transform, false); 

            MeshRenderer renderer = triangulation.AddComponent<MeshRenderer>();
            renderer.enabled = true;
            renderer.sharedMaterial = m_collisionMaterial;

            MeshFilter mf = triangulation.AddComponent<MeshFilter>();
            mf.sharedMesh = m_sofaMesh.SofaMeshTopology.m_mesh;

            m_collisionElement = new List<GameObject>();
            m_collisionElement.Add(triangulation);
            m_collisionVisuInit = true;
        }


        /// Method to show the collision elements
        protected void ShowCollisionElements()
        {
            if (m_collisionElement == null || m_collisionElement.Count == 0)
            {
                CreateCollisionElements();

                // still null
                if (m_collisionElement == null)
                    return;
            }

            foreach(GameObject elem in m_collisionElement)
            {
                if (elem != null)
                    elem.SetActive(true);
            }
        }

        /// Method to hide the collision elements
        protected void HideCollisionElements()
        {
            if (m_collisionElement == null)
                return;

            foreach (GameObject elem in m_collisionElement)
            {
                if (elem != null)
                    elem.SetActive(false);
            }
        }

        /// Method to update the collision elements positions
        protected void UpdateCollisionElements()
        {
            if (m_sofaMesh == null || m_collisionElement == null || m_collisionElement.Count == 0)
                return;
            if (this.m_componentType == "SphereCollisionModel" || this.m_componentType == "PointCollisionModel")
            {
                int nbrSpheres = Mathf.Min(m_collisionElement.Count, m_sofaMesh.NbVertices());
                for (int i = 0; i < nbrSpheres; i++)
                {
                    GameObject sphere = m_collisionElement[i];
                    if (sphere != null)
                        sphere.transform.localPosition = m_sofaMesh.GetPosition(i);
                }
            }
            else if (this.m_componentType == "TriangleCollisionModel")
            {
                GameObject triangulation = m_collisionElement[0];
                if (triangulation == null || m_sofaMesh.SofaMeshTopology == null)
                    return;
                Mesh sourceMesh = m_sofaMesh.SofaMeshTopology.m_mesh;
                MeshFilter mf = triangulation.GetComponent<MeshFilter>();
                if (sourceMesh == null || mf == null)
                    return;
                // Share the live topology rather than copying vertices into stale triangles.
                mf.sharedMesh = sourceMesh;
            }
        }

      
        //Work with URP and Base pipline 
        protected Material GetCollisionMaterial()
        {
            if (m_collisionMaterial != null)
                return m_collisionMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                // --- URP ---
                m_collisionMaterial = new Material(shader);
                m_collisionMaterial.SetFloat("_Surface", 1.0f); // 0 = Opaque, 1 = Transparent
                m_collisionMaterial.SetFloat("_Blend", 0.0f);   // 0 = Alpha
                m_collisionMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m_collisionMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m_collisionMaterial.SetInt("_ZWrite", 0);
                m_collisionMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m_collisionMaterial.SetColor("_BaseColor", m_collisionColor);
            }
            else if ((shader = Shader.Find("Standard")) != null)
            {
                // --- Built-in ---
                m_collisionMaterial = new Material(shader);
                m_collisionMaterial.SetFloat("_Mode", 2.0f); // 2 = Fade, 3 = Transparent
                m_collisionMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m_collisionMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m_collisionMaterial.SetInt("_ZWrite", 0);
                m_collisionMaterial.DisableKeyword("_ALPHATEST_ON");
                m_collisionMaterial.EnableKeyword("_ALPHABLEND_ON");
                m_collisionMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m_collisionMaterial.SetColor("_Color", m_collisionColor);
            }
            else
            {
                
                m_collisionMaterial = new Material(Shader.Find("Sprites/Default"));
                m_collisionMaterial.color = m_collisionColor;
            }

            m_collisionMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent; // 3000
            m_collisionMaterial.name = "SphereCollisionMaterial";
            return m_collisionMaterial;
        }
    }

} // namespace SofaUnity
