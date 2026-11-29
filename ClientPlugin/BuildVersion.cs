using System.Reflection;

[assembly: AssemblyVersion(ProtogenVirtualDisplays.BuildVersion.Version)]
[assembly: AssemblyFileVersion(ProtogenVirtualDisplays.BuildVersion.Version)]
[assembly: AssemblyInformationalVersion(ProtogenVirtualDisplays.BuildVersion.Version)]

namespace ProtogenVirtualDisplays;

// Shared by local builds and Pulsar's source compiler.
internal static class BuildVersion
{
    public const string Version = "1.0.0";
}
