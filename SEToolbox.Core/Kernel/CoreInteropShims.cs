using System;
using System.Reflection;
using System.Text;
using VRage.Game;

namespace SEToolbox.Interop
{
    internal static class CoreInteropExtensions
    {
        public static string AllMessages(this Exception ex)
        {
            if (ex == null) return string.Empty;
            var sb = new StringBuilder();
            while (ex != null)
            {
                if (sb.Length > 0) sb.Append(" -> ");
                sb.Append(ex.Message);
                ex = ex.InnerException;
            }
            return sb.ToString();
        }

        public static float ToLength(this MyCubeSize cubeSize)
        {
            return cubeSize == MyCubeSize.Large ? 2.5f : 0.5f;
        }

        public static T GetStaticField<T>(this Type type, string fieldName)
        {
            var field = type?.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return field != null ? (T)field.GetValue(null) : default;
        }
    }

    internal static class ReflectionUtil
    {
        public static Type GetTypeFromBase(Type baseType, string typeName)
        {
            if (baseType == null || string.IsNullOrEmpty(typeName)) return null;
            return baseType.Assembly.GetType(typeName, false);
        }

        public static T ConstructPrivateClass<T>(Type[] paramTypes, params object[] paramValues)
        {
            var ctor = typeof(T).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, paramTypes, null);
            return ctor != null ? (T)ctor.Invoke(paramValues) : default;
        }
    }
}

namespace SEToolbox.Support
{
    internal static class GlobalSettings
    {
        public static readonly GlobalSettingsInstance Default = new GlobalSettingsInstance();
        public static Version GetAppVersion() => Assembly.GetExecutingAssembly().GetName().Version;
    }

    internal sealed class GlobalSettingsInstance
    {
        public bool AlwaysLoadFromXml { get; set; }
        public bool? UseCustomResource { get; set; }
        public string CustomResourcePath { get; set; }
        public string SEBinPath => SEToolbox.Core.Kernel.SeKernelHost.GameBinPath;
        public string SEContentPath => SEToolbox.Core.Kernel.SeKernelHost.ContentPath;
    }

    internal static class ToolboxUpdater
    {
        public static string GetApplicationFilePath() => SEToolbox.Core.Kernel.SeKernelHost.GameBinPath;
        public static string GetApplicationContentPath() => SEToolbox.Core.Kernel.SeKernelHost.ContentPath;
    }
}
