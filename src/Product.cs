using System.Reflection;
using System.Runtime.Versioning;

[assembly: AssemblyProduct("Study Timer")]
[assembly: AssemblyVersion(StudyTimer.Product.Version)]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace StudyTimer
{
    static class Product
    {
        public const string Name = "Study Timer";
        public const string Version = "1.2.0";
        // Windows matches the running app to its Start menu entry by this id. Taskbar pinning depends on it.
        public const string AppId = "Piziota.StudyTimer.Desktop";
    }
}
