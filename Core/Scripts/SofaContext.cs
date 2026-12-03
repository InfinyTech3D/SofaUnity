using System.Collections;
using System.Collections.Generic;
using System.IO;
using System;
using UnityEngine;
using SofaUnityAPI;


namespace SofaUnity
{
    /// <summary>
    /// Main class that map the Sofa Context API to a Unity GameObject
    /// This class will control the simulation parameters and load Sofa scene creating a hiearachy between objects.
    /// </summary>
    [ExecuteInEditMode]
    public class SofaContext : MonoBehaviour
    {
        ////////////////////////////////////////////
        //////       SofaContext members       /////
        ////////////////////////////////////////////

        /// Pointer to the Sofa Context API.
        private SofaContextAPI m_impl = null;

        /// Pointer to the SofaDAGNodeManager which is used to recreate the SOFA node hierarchy
        private SofaDAGNodeManager m_nodeGraphMgr = null;

        /// Pointer to the PluginManager which hold the list of sofa plugin to be loaded
        [SerializeField]
        private PluginManagerInterface m_pluginMgr = null;

        /// Pointer to the SceneFileManager which is used to check the file and hold the filename and paths.
        [SerializeField]
        private SceneFileManager m_sceneFileMgr = null;

        private SofaGraphicAPI m_graphicAPI = null;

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

#if UNITY_WEBGL && !UNITY_EDITOR
        private string m_webGLScenePath;
        private string m_webGLPreparedScene;
        private bool m_webGLInitializationFailed;
        private int m_webGLStepCount;

        private bool PrepareWebGLScene()
        {
            try
            {
                string scene = GetWebGLRelativeScenePath(m_sceneFileMgr?.SceneFilename);
                if (m_webGLPreparedScene == scene && !string.IsNullOrEmpty(m_webGLScenePath)
                    && File.Exists(m_webGLScenePath))
                    return true;

                string resourceRoot = GetWebGLPackageResourcePath(scene);
                TextAsset manifest = Resources.Load<TextAsset>(resourceRoot + "/manifest");
                if (manifest == null)
                    throw new FileNotFoundException("Scene not packaged. In the Editor, select SofaContext and use Tools > SOFA > Package Selected Scene for WebGL: " + scene);

                string[] files = manifest.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                string directory = Path.Combine(Application.persistentDataPath, resourceRoot, "files");
                // Recreate this generated package on each player startup, not the whole persistent filesystem.
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
                Directory.CreateDirectory(directory);

                bool hasScene = false;
                for (int i = 0; i < files.Length; i++)
                {
                    string relative = files[i];
                    ValidateWebGLRelativePath(relative);
                    string resource = resourceRoot + "/file_" + i.ToString("D6");
                    TextAsset asset = Resources.Load<TextAsset>(resource);
                    if (asset == null)
                        throw new FileNotFoundException("Missing packaged file: " + relative);

                    string destination = Path.Combine(directory, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    File.WriteAllBytes(destination, asset.bytes);
                    if (relative == scene)
                        hasScene = true;
                }

                if (!hasScene)
                    throw new FileNotFoundException("Manifest does not contain selected scene: " + scene);

                m_webGLScenePath = Path.Combine(directory, scene);
                ResolveWebGLMeshPaths(m_webGLScenePath, directory);
                m_webGLPreparedScene = scene;
                Debug.Log("[SOFA WebGL] Selected scene: " + scene);
                Debug.Log("[SOFA WebGL] Scene files ready: " + m_webGLScenePath + " (" + files.Length + " files)");
                return true;
            }
            catch (Exception ex)
            {
                m_webGLScenePath = null;
                m_webGLPreparedScene = null;
                Debug.LogError("[SOFA WebGL] Resource preparation failed: " + ex);
                return false;
            }
        }

        // Rewrite file-valued attributes in the extracted XML copy only.
        // SOFA's topology loader may not resolve relative paths on WebGL.
        private static void ResolveWebGLMeshPaths(string scenePath, string packageDirectory)
        {
            string sceneDirectory = Path.GetDirectoryName(scenePath);
            string packageRoot = Path.GetFullPath(packageDirectory).TrimEnd('/') + "/";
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
            foreach (System.Xml.XmlAttribute attribute in
                xml.SelectNodes("//@filename | //@fileTopology"))
            {
                string value = attribute.Value.Trim();
                if (string.IsNullOrEmpty(value) || value.StartsWith("@") ||
                    value.Contains("://"))
                    continue;

                string relative = value.Replace('\\', '/');
                if (Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0)
                {
                    Debug.LogWarning("[SOFA WebGL] Leaving absolute asset reference unchanged: " + value);
                    continue;
                }

                string absolute = Path.GetFullPath(Path.Combine(sceneDirectory, relative))
                    .Replace('\\', '/');

                if (!absolute.StartsWith(packageRoot, StringComparison.Ordinal) ||
                    !File.Exists(absolute))
                {
                    Debug.LogWarning("[SOFA WebGL] Unresolved scene asset: " + value);
                    continue;
                }

                attribute.Value = absolute;
                resolved++;
            }

            if (resolved > 0)
                xml.Save(scenePath);

            Debug.Log("[SOFA WebGL] Resolved " + resolved + " scene asset paths.");
        }

        private bool LoadWebGLScene()
        {
            if (m_impl == null || !PrepareWebGLScene())
            {
                m_webGLInitializationFailed = true;
                IsSofaUpdating = false;
                return false;
            }

            int result = SofaContextAPI.sofaPhysicsAPI_loadScene(
                m_impl.getSimuContext(), m_webGLScenePath);

            Debug.Log("[SOFA WebGL] Scene loading result: " + result);

            if (result != 0)
            {
                m_webGLInitializationFailed = true;
                IsSofaUpdating = false;
                return false;
            }

            m_webGLInitializationFailed = false;
            m_webGLStepCount = 0;
            Debug.Log("[SOFA WebGL] Native DAG nodes: " + m_impl.getNbrDAGNode());
            return true;
        }
#endif

        List<SofaRayCaster> m_casters = null;

        ////////////////////////////////////////////
        ////////          parameters         ///////
        ////////////////////////////////////////////

        /// Parameter to activate logging of this Sofa GameObject
        public bool m_log = false;

        /// Booleen to update sofa simulation
        public bool IsSofaUpdating = true;

        /// Booleen to activate sofa message handler
        public bool CatchSofaMessages = true;

        /// Booleen to start Sofa simulation on Play
        //public bool StartOnPlay = true;

        public bool StepbyStep = false;

        [SerializeField]
        
        protected bool m_asyncSimulation = false;

        /// Parameter: Vector representing the gravity force.
        [SerializeField]
        protected Vector3 m_gravity = new Vector3(0f, -9.8f, 0f);

        /// Parameter: Float representing the simulation timestep to use.
        [SerializeField]
        protected float m_timeStep = 0.02f; // ~ 1/60


        ////////////////////////////////////////////
        //////      SofaContext accessors      /////
        ////////////////////////////////////////////

        /// Getter of current Sofa Context API, @see m_impl
        public IntPtr GetSimuContext()
        {
            if (m_impl == null)
                Init();

#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_webGLInitializationFailed)
                return IntPtr.Zero;
#endif

            if (m_impl == null) // still null
            {
                Debug.LogError("Error: SofaContext has not be created. method getSimuContext return IntPtr.Zero");
                return IntPtr.Zero;
            }
            return m_impl.getSimuContext();
        }

        /// getter to the \sa PluginManager m_pluginMgr
        public PluginManagerInterface PluginManagerInterface
        {
            get { return m_pluginMgr; }
        }

        /// getter to the \sa SceneFileManager m_sceneFileMgr
        public SceneFileManager SceneFileMgr
        {
            get { return m_sceneFileMgr; }
        }

        /// getter to the \sa SofaDAGNodeManager m_nodeGraphMgr
        public SofaDAGNodeManager NodeGraphMgr
        {
            get { return m_nodeGraphMgr; }
        }

        /// getter to the \sa SofaGraphicAPI m_graphicAPI
        public SofaGraphicAPI SofaGraphicAPI
        {
            get { return m_graphicAPI; }
        }

        public string SofaVersion
        {
            get
            {
                if (m_impl != null)
                    return m_impl.m_sofaVersion;
                else
                    return "undefined";
            }
        }

        /// Getter/Setter of current gravity @see m_gravity
        public Vector3 Gravity
        {
            get { return m_gravity; }
            set
            {
                if (m_gravity != value)
                {
                    m_gravity = value;
                    if (m_impl != null)
                        m_impl.setGravity(m_gravity);
                }
            }
        }


        /// Getter/Setter of current timeStep @see m_timeStep
        public float TimeStep
        {
            get { return m_timeStep; }
            set
            {
                if (m_timeStep != value && value > 0.0f)
                {
                    m_timeStep = value;
                    if (m_impl != null)
                        m_impl.timeStep = m_timeStep;
                }
            }
        }

        /// Getter/Setter asynchronous simulation
        public bool AsyncSimulation
        {
            get { return m_asyncSimulation; }
            set {
                if (!Application.isPlaying)
                    m_asyncSimulation = value;
            }
        }

        /// Setter to unload the current scene and clear the sofa context. Will call @sa ClearSofaScene.
        public bool UnLoadScene
        {
            set
            {
                if (value && m_impl != null)
                {
                    if (m_log)
                        Debug.Log("#### SofaContext UnLoadScene: " + value);

                    ClearSofaScene();
                }
            }
        }

        /// Setter to reload the current scene. Will clear SOFA scene and reload it internally. Then will reconnect the graph in Unity. Will call @sa ReloadSofaScene.
        public bool ReloadScene
        {
            set
            {
                if (value && m_impl != null)
                {
                    if (m_log)
                        Debug.Log("#### SofaContext ReloadScene: " + value);

                    ReloadSofaScene();
                }
            }
        }


        /// Setter to change the scene path. Will change SceneFileManager variable without any reload. Warning this assume the scene file is already loaded in SOFA and is exactly the same.
        public bool ChangeScenePath(string newPath)
        {
            if (m_sceneFileMgr == null) {
                Debug.LogError("SofaContext::ChangeScenePath: m_sceneFileMgr is null, cannot change scene path.");
                return false;
            }
            
            if (m_log)
                Debug.Log("#### SofaContext ChangeScenePath to: " + newPath);
            
            return m_sceneFileMgr.ChangeSceneFilepathNoLoad(newPath);
        }


        ////////////////////////////////////////////
        ////////      scale conversions      ///////
        ////////////////////////////////////////////

        public Vector3 GetScaleSofaToUnity()
        {
            return new Vector3(this.transform.localScale.x, this.transform.localScale.y, this.transform.localScale.z);
        }

        public Vector3 GetScaleUnityToSofa()
        {
            Vector3 scale = new Vector3(this.transform.localScale.x, this.transform.localScale.y, this.transform.localScale.z);
            for (int i = 0; i < 3; i++)
                if (scale[i] != 0)
                    scale[i] = 1 / scale[i];

            return scale;
        }

        public float GetFactorSofaToUnity(int dir = -1)
        {
            Vector3 scale = this.transform.localScale;
            float factor;
            if (dir == -1)
                factor = (Math.Abs(scale.x) + Math.Abs(scale.y) + Math.Abs(scale.z)) / 3;
            else
                factor = scale[dir];

            return factor;
        }

        public float GetFactorUnityToSofa(int dir = -1)
        {
            float factor = GetFactorSofaToUnity(dir);               
            if (factor != 0.0f) factor = 1 / factor;

            return factor;
        }


        ////////////////////////////////////////////
        ////////       Behavior methods      ///////
        ////////////////////////////////////////////

        
        public bool breakerActivated = false;
        private int cptBreaker = 0;
        private int countDownBreaker = 10;
        public void BreakerProcedure()
        {
            breakerActivated = true;
            cptBreaker = 0;
        }

     
        public void RegisterRayCaster(SofaRayCaster obj)
        {
            if (m_casters == null)
                m_casters = new List<SofaRayCaster>();
            m_casters.Add(obj);
        }


        /// List of SofaDAGNode in the graph
        [SerializeField]
        private List<SofaBaseObject> m_objects = null;

        public void RegisterSofaObject(SofaBaseObject obj)
        {
            m_objects.Add(obj);
        }
       
        
        /// Method called at GameObject creation.
        void Awake()
        {
            if (m_log)
            {
                if (Application.isPlaying)
                    Debug.Log("#### SofaContext is playing | StartOnPlay: " + IsSofaUpdating);
                else
                    Debug.Log("#### SofaContext is editor | StartOnPlay: " + IsSofaUpdating);
            }

            //if (Application.isPlaying && StartOnPlay == false)
            //    return;

            this.gameObject.tag = "GameController";
            if (m_objects == null)
                m_objects = new List<SofaBaseObject>();

            if (this.PreStartSofa())
            {
                StartSofa();
#if UNITY_WEBGL && !UNITY_EDITOR
                if (m_webGLInitializationFailed || m_impl == null)
                    return;
#endif
                PostStartSofa();
            }
            else
            {
                Debug.LogError("SofaContext::PreStartSofa returns error, SOFA start will not be called.");
            }
        }


        /// Method called at GameObject destruction.
        void OnDestroy()
        {
            if(m_log)
                Debug.Log("SofaContext::OnDestroy stop called.");

            if (m_impl != null)
            {
                if (m_log)
                    Debug.Log("SofaContext::OnDestroy stop now.");                

                if (m_log)
                    Debug.Log("## SofaContext status before stop: " + m_impl.contextStatus());

                m_impl.stop();

                if (m_log)
                    Debug.Log("## SofaContext status after stop: " + m_impl.contextStatus());

                m_impl.unload();

                if (m_log)
                    Debug.Log("## SofaContext status after unload: " + m_impl.contextStatus());

                DoCatchSofaMessages();
                if (isMsgHandlerActivated)
                {
                    m_impl.activateMessageHandler(false);
                    isMsgHandlerActivated = false;
                }

                m_impl.Dispose();
            }
        }

        private void OnApplicationQuit()
        {
            if (m_casters != null)
            {
                foreach (SofaRayCaster child in m_casters)
                {
                    if (child != null)
                        child.StopRay();
                }
            }
        }


        // public method to be implemented by child to preprocess thing before starting SOFA
        public virtual bool PreStartSofa()
        {
            return true;
        }

        protected void StartSofa()
        {
            // Call the init method to create the Sofa Context
            Init();

            if (m_impl == null)
            {
                this.enabled = false;
                this.gameObject.SetActive(false);
                return;
            }

            breakerActivated = false;
            cptBreaker = 0;
        }


        // public method to be implemented by child to preprocess thing before starting SOFA
        public virtual bool PostStartSofa()
        {
            return true;
        }


        public void ResetSofa()
        {
            if (m_impl != null)
            {
                m_impl.reset();
            }
        }


        /// Internal Method to init the SofaContext object
        void Init()
        {
            //if (this.transform.localScale.x > 0)
            //{
            //    Vector3 scale = this.transform.localScale;
            //    //scale.x *= -1;
            //    this.transform.localScale = scale;
            //}

            if (m_log)
                Debug.Log("## SofaContext ## init ");

#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_webGLInitializationFailed)
                return;

            m_asyncSimulation = false;
            if (m_objects == null)
                m_objects = new List<SofaBaseObject>();

            // Scene preparation is performed by LoadWebGLScene after SceneFileManager is initialized.
#endif

            // Check and get the Sofa context
            if (m_impl == null)
                m_impl = new SofaContextAPI(m_asyncSimulation);

            if (m_impl == null)
            {
                Debug.LogError("Error while creating SofaContextAPI");
                return;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_impl.getSimuContext() == IntPtr.Zero)
            {
                m_webGLInitializationFailed = true;
                IsSofaUpdating = false;
                Debug.LogError("[SOFA WebGL] Native context initialization failed.");
                return;
            }
#endif
            DoCatchSofaMessages();

            SofaComponentFactory.InitBaseFactoryType();


            // Create the NodeMgr
            if (m_nodeGraphMgr == null)
                m_nodeGraphMgr = new SofaDAGNodeManager(this, m_impl);
            else // TODO make this serializable might help for custom simulation in futur.
                Debug.LogWarning("## m_nodeGraphMgr already created...");

            // Create the GraphicAPI
            if (m_graphicAPI == null)
                m_graphicAPI = new SofaGraphicAPI();
            else 
                Debug.LogWarning("## m_graphicAPI already created...");


            // Craete Plugin Mgr. // TODO: Need to connect that with the scene loading
            if (m_pluginMgr == null)
                m_pluginMgr = new PluginManagerInterface(m_impl);
            else
                m_pluginMgr.SetSofaContextAPI(m_impl);

            // Load SOFA plugins
#if !UNITY_ANDROID && (!UNITY_WEBGL || UNITY_EDITOR)
            m_pluginMgr.LoadPlugins();
#endif
#if !UNITY_WEBGL || UNITY_EDITOR
            if (m_log)
            {
                m_pluginMgr.printAvailablePlugin();
            }
#endif
                
            // start sofa instance
            if (m_log)
                Debug.Log("## SofaContext status before start: " + m_impl.contextStatus());

            m_impl.start();

            if (m_log)
                Debug.Log("## SofaContext status after start: " + m_impl.contextStatus());

            // Create SOFA scene file manager
            if (m_sceneFileMgr == null)
                m_sceneFileMgr = new SceneFileManager(this);
            else
                m_sceneFileMgr.SetSofaContext(this);

            // If already has a scene, reconnect it in DAGNode mgr
            SofaDAGNode rootNode = this.gameObject.GetComponent<SofaDAGNode>();
            if (rootNode == null) // first creation
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                LoadSofaScene();
#else
                m_nodeGraphMgr.LoadNodeGraph();
#endif
            }
            else
            {
                // reconnect the full graph
                ReconnectSofaScene();
            }
                

            if (m_log)
                Debug.Log("## SofaContext status end init: " + m_impl.contextStatus());
            
#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_webGLInitializationFailed)
                return;
            Debug.Log("[SOFA WebGL] SOFA version: " + SofaVersion);
#endif

            // set gravity and timestep if changed in editor
            m_impl.timeStep = m_timeStep;
            m_impl.setGravity(m_gravity);

            // Check message form SOFA side at end of Init
            DoCatchSofaMessages();
        }


        float updateFPSRate = 4.0f;  // 4 updates per sec.
        float nextFPSUpdate = 0.25f;
        public float SimulationFPS = 0.0f;

        protected int countStep = 0;
        protected List<float> m_times = new List<float>();
        protected List<float> m_sofaTimes = new List<float>();

        // Update is called once per fix frame
        void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_webGLInitializationFailed || m_impl == null)
                return;
#endif
            // log sofa messages
            DoCatchSofaMessages();

            // only if scene is playing or if sofa is running
            if (IsSofaUpdating == false || Application.isPlaying == false) return;

            if (m_asyncSimulation)
                UpdateImplASync();
            else
                UpdateImplSync();

            

            // counter if need to freeze the simulation for several iterations
            cptBreaker++;
            if (cptBreaker == countDownBreaker)
            {
                cptBreaker = 0;
                breakerActivated = false;
            }

            if (StepbyStep)
            {
                IsSofaUpdating = false;
                StepbyStep = false;
            }

            if (Time.time > nextFPSUpdate && m_impl != null)
            {
                nextFPSUpdate += 1.0f / updateFPSRate;
                SimulationFPS = m_impl.GetSimulationFPS();
            }

            //if (countStep % 100 == 0)
            //{
            //    m_times.Add(Time.time);
            //    float sofaTime = m_impl.GetTime();
            //    m_sofaTimes.Add(sofaTime);
                
            //    Debug.Log("Step: " + countStep + " | time: " + Time.time + " | SOFA: " + sofaTime);

            //    if (countStep == 1000)
            //    {
            //        Debug.Log(m_times[0] + "," + m_times[1] + "," + m_times[2] + ","
            //            + m_times[3] + "," + m_times[4] + "," + m_times[5] + ","
            //            + m_times[6] + "," + m_times[7] + "," + m_times[8] + ","
            //            + m_times[9] + "," + m_times[10]);

            //        Debug.Log(m_sofaTimes[0] + "," + m_sofaTimes[1] + "," + m_sofaTimes[2] + ","
            //         + m_sofaTimes[3] + "," + m_sofaTimes[4] + "," + m_sofaTimes[5] + ","
            //         + m_sofaTimes[6] + "," + m_sofaTimes[7] + "," + m_sofaTimes[8] + ","
            //         + m_sofaTimes[9] + "," + m_sofaTimes[10]);
            //    }
            //}
            //countStep++;
        }
                

        private float nextUpdate = 0.0f;

        protected void UpdateImplSync()
        {
            //if (Time.time >= nextUpdate)
            {
                nextUpdate += m_timeStep;

                m_impl.step();
#if UNITY_WEBGL && !UNITY_EDITOR
                if (++m_webGLStepCount % 100 == 0)
                    Debug.Log("[SOFA WebGL] Step " + m_webGLStepCount + " | simulation time: " + m_impl.GetTime());
#endif

                if (m_nodeGraphMgr != null)
                    m_nodeGraphMgr.PropagateSetDirty(true);
            }
        }

        protected void UpdateImplASync()
        {
            if (Time.time >= nextUpdate)
            {
                nextUpdate += m_timeStep;

                // if physics simulation async step is still running do not wait and return the control to Unity
                if (m_impl.isAsyncStepCompleted())
                {
//                    Debug.Log("isAsyncStepCompleted: YES ");

                    // physics simulation step completed and is not running
                    // perform data synchronization safely (no need of synchronization locks)                        
                    if (m_nodeGraphMgr != null)
                        m_nodeGraphMgr.PropagateSetDirty(true);

                    // update the ray casters
                    if (m_casters != null)
                    {
                        // Set all objects to dirty to force and update.
                        foreach (SofaRayCaster child in m_casters)
                        {
                            //child.setDirty();
                            child.CastRay();
                            //Debug.Log(child.name);
                        }
                    }

                    //m_impl.step();
                    // run a new physics simulation async step
                    m_impl.asyncStep();
                }
                else
                {
//                    Debug.Log("isAsyncStepCompleted: NO ");
                }
            }
        }

        private bool isMsgHandlerActivated = false;
        protected void DoCatchSofaMessages()
        {
            if (m_impl == null)
                return;

            // first time activated
            if (CatchSofaMessages && !isMsgHandlerActivated)
            {
                m_impl.activateMessageHandler(true);
                isMsgHandlerActivated = true;
            }
            else if(!CatchSofaMessages && isMsgHandlerActivated)
            {
                m_impl.activateMessageHandler(false);
                isMsgHandlerActivated = false;
            }

            if (isMsgHandlerActivated)
            {
                 m_impl.DisplayMessages();
            }
        }

        

        /// Method to load a filename and create GameObject per Sofa object found.
        public void LoadSofaScene()
        {
            if (m_sceneFileMgr == null)
                return;

#if !UNITY_WEBGL || UNITY_EDITOR
            if (m_log)
                Debug.Log("## SofaContext ## loadFilename: " + m_sceneFileMgr.AbsoluteFilename());
#endif

            // load scene file in SOFA
            if (m_impl == null)
            {
                Debug.LogError("m_impl is null");
                return;
            }
            
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!LoadWebGLScene())
                return;
#else
            m_impl.loadScene(m_sceneFileMgr.AbsoluteFilename());
#endif

            // Retrieve current timestep and gravity
            m_timeStep = m_impl.timeStep;
            m_gravity = m_impl.getGravity();

            // recreate node hiearchy in unity
            m_nodeGraphMgr.LoadNodeGraph();

            DoCatchSofaMessages();
        }


        /// Method to reconnect the current scene already loaded in SOFA with the existing Unity GameObject Hierarchy.
        protected void ReconnectSofaScene()
        {
            if (m_sceneFileMgr == null)
                return;

            // load scene file in SOFA
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!LoadWebGLScene())
                return;
#else
            if (m_sceneFileMgr.SceneFilename.Length != 0)
            {
                if (!m_sceneFileMgr.checkFileExists())
                    m_sceneFileMgr.restorePath();

                m_impl.loadScene(m_sceneFileMgr.AbsoluteFilename());
            }
#endif

            // This is cause of error. TODO: find a way to not retrieve those values only if they have been changed intentionnaly in the editor
            m_timeStep = m_impl.timeStep;
            m_gravity = m_impl.getGravity();

            // re-create objects after scene loading and before graph reconnection
            foreach (SofaBaseObject obj in m_objects)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (obj == null)
                {
                    Debug.LogWarning("[SOFA WebGL] Skipping missing SofaBaseObject reference.");
                    continue;
                }
#endif
                obj.Reconnect(this);
            }

            // reconnect node hiearchy in unity
            m_nodeGraphMgr.ReconnectNodeGraph();

            DoCatchSofaMessages();
        }


        /// Method to reload the current scene. Will clear SOFA scene and reload it internally. Then will reconnect the graph in Unity.
        public void ReloadSofaScene()
        {
            m_impl.stop();
            m_impl.unload();

            ReconnectSofaScene();

#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_webGLInitializationFailed)
                return;
#endif
            m_impl.start();
        }


        /// Method to clear the current scene in SOFA and clear the graph in Unity.
        public void ClearSofaScene()
        {
            m_impl.stop();
            m_impl.unload();
            m_nodeGraphMgr.ClearManager();
            m_impl.start();
        }

        
        public void SofaKeyPressEvent(int keyId)
        {
            m_impl.SofaKeyPressEvent(keyId);
        }

        public void SofaKeyReleaseEvent(int keyId)
        {
            m_impl.SofaKeyReleaseEvent(keyId);
        }

    }
}
