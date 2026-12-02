using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Sandbox;
using Sandbox.Definitions;
using Sandbox.Game;
using Sandbox.Game.World;
using SEToolbox.Interop;
using SpaceEngineers.Game;
using VRage;
using VRage.Collections;
using VRage.FileSystem;
using VRage.Game;
using VRage.Game.ObjectBuilder;
using VRage.ObjectBuilders;
using VRage.Plugins;
using VRageRender;

namespace SEToolbox.Core.Kernel
{
    /// <summary>
    /// Headless Space Engineers runtime bootstrapper (zero WPF / zero WinForms).
    /// </summary>
    public static class SeKernelHost
    {
        private static readonly object SyncLock = new object();
        private static bool _initialized;
        private static bool _definitionsLoaded;

        public static string GameBinPath { get; private set; }
        public static string ContentPath { get; private set; }
        public static string UserDataPath { get; private set; }

        public static bool IsInitialized => _initialized;

        public static byte[] ReadContentBytes(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                Initialize();
                using (var stream = MyFileSystem.OpenRead(path))
                {
                    if (stream == null) return null;
                    using (var ms = new MemoryStream())
                    {
                        stream.CopyTo(ms);
                        return ms.ToArray();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        public static void Configure(string binPath, string contentPath, string userDataPath)
        {
            lock (SyncLock)
            {
                if (!string.IsNullOrWhiteSpace(binPath) && Directory.Exists(binPath))
                    GameBinPath = binPath;
                if (!string.IsNullOrWhiteSpace(contentPath) && Directory.Exists(contentPath))
                    ContentPath = contentPath;
                if (!string.IsNullOrWhiteSpace(userDataPath) && Directory.Exists(userDataPath))
                    UserDataPath = userDataPath;
            }
        }

        public static void Initialize(string binPath = null)
        {
            lock (SyncLock)
            {
                if (_initialized)
                    return;

                GameBinPath = !string.IsNullOrWhiteSpace(binPath) && Directory.Exists(binPath)
                    ? binPath
                    : (!string.IsNullOrWhiteSpace(GameBinPath) && Directory.Exists(GameBinPath) ? GameBinPath : ResolveBinPath());

                ContentPath = !string.IsNullOrWhiteSpace(ContentPath) && Directory.Exists(ContentPath)
                    ? ContentPath
                    : ResolveContentPath(GameBinPath);

                if (string.IsNullOrWhiteSpace(UserDataPath) || !Directory.Exists(UserDataPath))
                {
                    UserDataPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "SpaceEngineers");
                }

                MyFileSystem.ExePath = GameBinPath;
                VRage.Utils.MyLog.Default = MySandboxGame.Log;
                typeof(MyTexts).TypeInitializer?.Invoke(null, null);
                MyFileSystem.Init(ContentPath, UserDataPath);
                MyFileSystem.InitUserSpecific(null);

                try
                {
                    var localizationPath = Path.Combine(ContentPath, "Data", "Localization");
                    if (Directory.Exists(localizationPath))
                    {
                        var codes = System.Threading.Thread.CurrentThread.CurrentUICulture.IetfLanguageTag
                            .Split(new[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
                        var maincode = codes.Length > 0 ? codes[0] : "en";
                        var subcode = codes.Length > 1 ? codes[1] : null;
                        MyTexts.Clear();
                        MyTexts.LoadTexts(localizationPath, maincode, subcode);
                    }
                }
                catch
                {
                    // Localization loading is best-effort; fallback to subtype names if missing.
                }

                MyVRage.Init(new ToolboxPlatform());
                MyVRage.Platform.Init();
                ParallelTasks.Parallel.Scheduler = new ParallelTasks.PrioritizedScheduler(Math.Max(Environment.ProcessorCount / 2, 1), amd: true, setup: null);
                MyRenderProxy.Initialize(new MyNullRender());

                SpaceEngineersGame.SetupBasicGameInfo();
                MySandboxGame.Config = new Sandbox.Engine.Utils.MyConfig("SpaceEngineers.cfg");
                MySandboxGame.Config.Load();
                SpaceEngineersGame.SetupPerGameSettings();
                MyPerGameSettings.UpdateOrchestratorType = null;

                MySandboxGame.Static = (MySandboxGame)FormatterServices.GetUninitializedObject(typeof(MySandboxGame));
                var invokeDataType = typeof(MySandboxGame).GetNestedType("MyInvokeData", BindingFlags.NonPublic);
                if (invokeDataType != null)
                {
                    var queueType = typeof(MyConcurrentQueue<>).MakeGenericType(invokeDataType);
                    typeof(MySandboxGame).GetField("m_invokeQueue", BindingFlags.NonPublic | BindingFlags.Instance)
                        ?.SetValue(MySandboxGame.Static, Activator.CreateInstance(queueType, 32));
                    typeof(MySandboxGame).GetField("m_invokeQueueExecuting", BindingFlags.NonPublic | BindingFlags.Instance)
                        ?.SetValue(MySandboxGame.Static, Activator.CreateInstance(queueType, 32));
                }

                MyPlugins.RegisterGameAssemblyFile(MyPerGameSettings.GameModAssembly);
                if (MyPerGameSettings.GameModBaseObjBuildersAssembly != null)
                    MyPlugins.RegisterBaseGameObjectBuildersAssemblyFile(MyPerGameSettings.GameModBaseObjBuildersAssembly);
                MyPlugins.RegisterGameObjectBuildersAssemblyFile(MyPerGameSettings.GameModObjBuildersAssembly);
                MyPlugins.RegisterSandboxAssemblyFile(MyPerGameSettings.SandboxAssembly);
                MyPlugins.RegisterSandboxGameAssemblyFile(MyPerGameSettings.SandboxGameAssembly);
                MyPlugins.Load();

                MyGlobalTypeMetadata.Static.Init();

                if (MySession.Static == null)
                {
                    var session = (MySession)FormatterServices.GetUninitializedObject(typeof(MySession));
                    session.Settings = new MyObjectBuilder_SessionSettings { EnableVoxelDestruction = true };
                    MySession.Static = session;
                }

                _initialized = true;
            }
        }

        public static void LoadDefinitions()
        {
            Initialize();
            lock (SyncLock)
            {
                if (_definitionsLoaded)
                    return;

                if (MyDefinitionManager.Static != null)
                {
                    try
                    {
                        if (!MyDefinitionManager.Static.GetAllDefinitions().Any())
                        {
                            MyDefinitionManager.Static.PreloadDefinitions();
                            MyDefinitionManager.Static.LoadData(new List<MyObjectBuilder_Checkpoint.ModItem>());
                        }
                        _definitionsLoaded = true;
                    }
                    catch
                    {
                        _definitionsLoaded = false;
                    }
                }
            }
        }

        private static string ResolveBinPath()
        {
            var localBase = AppDomain.CurrentDomain.BaseDirectory;
            if (File.Exists(Path.Combine(localBase, "VRage.Game.dll")))
                return localBase;

            var candidates = new[]
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64",
                @"D:\SteamLibrary\steamapps\common\SpaceEngineers\Bin64",
                @"E:\SteamLibrary\steamapps\common\SpaceEngineers\Bin64"
            };

            foreach (var c in candidates)
            {
                if (Directory.Exists(c) && File.Exists(Path.Combine(c, "VRage.Game.dll")))
                    return c;
            }

            return localBase;
        }

        private static string ResolveContentPath(string binPath)
        {
            if (!string.IsNullOrEmpty(binPath))
            {
                var parent = Directory.GetParent(binPath.TrimEnd(Path.DirectorySeparatorChar));
                if (parent != null)
                {
                    var content = Path.Combine(parent.FullName, "Content");
                    if (Directory.Exists(content))
                        return content;
                }
            }

            var steamCandidates = new[]
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Content",
                @"C:\Program Files\Steam\steamapps\common\SpaceEngineers\Content",
                @"D:\SteamLibrary\steamapps\common\SpaceEngineers\Content",
                @"E:\SteamLibrary\steamapps\common\SpaceEngineers\Content"
            };

            foreach (var c in steamCandidates)
            {
                if (Directory.Exists(c))
                    return c;
            }

            return Path.Combine(binPath ?? AppDomain.CurrentDomain.BaseDirectory, "Content");
        }
    }
}

namespace SEToolbox.Interop
{
    /// <summary>
    /// Minimal headless SpaceEngineersCore facade for shared services compiled into SEToolbox.Core.
    /// </summary>
    public static class SpaceEngineersCore
    {
        public static readonly CoreResources Resources = new CoreResources();

        public static void LoadDefinitions()
        {
            SEToolbox.Core.Kernel.SeKernelHost.LoadDefinitions();
        }
    }

    public sealed class CoreResources
    {
        public IEnumerable<MyBlueprintDefinitionBase> BlueprintDefinitions =>
            MyDefinitionManager.Static == null
                ? Array.Empty<MyBlueprintDefinitionBase>()
                : (IEnumerable<MyBlueprintDefinitionBase>)MyDefinitionManager.Static.GetBlueprintDefinitions();

        public IEnumerable<MyCubeBlockDefinition> CubeBlockDefinitions =>
            MyDefinitionManager.Static == null
                ? Array.Empty<MyCubeBlockDefinition>()
                : MyDefinitionManager.Static.GetAllDefinitions().OfType<MyCubeBlockDefinition>();

        public List<MyCharacterDefinition> CharacterDefinitions =>
            MyDefinitionManager.Static == null
                ? new List<MyCharacterDefinition>()
                : MyDefinitionManager.Static.Characters.ToList();
    }
}

namespace SEToolbox.Properties
{
    internal static class Resources
    {
        public static string ErrorLoadFileError => "Error loading file '{0}': {1}";
    }
}
