using System.Reflection;
using System.Runtime.CompilerServices;

namespace Aow.Formats;

/// <summary>
/// Loads the units assembly and runs its module initializer, which registers the catalogs.
/// <see cref="Assembly.Load(string)"/> returns before that initializer runs, so a reader that
/// has not used a game type misses every enum until this method runs it. The load stays outside
/// the catalog lock, because that lock is not recursive and the initializer takes it.
/// </summary>
internal static class UnitAssembly
{
    // The initializer can take this lock again on the same thread. System.Threading.Lock is not recursive.
#pragma warning disable IDE0330
    private static readonly object s_load = new();
#pragma warning restore IDE0330
    private static bool s_loaded;

    /// <summary>
    /// True when this call loaded the assembly. A later call returns false. A process without the
    /// assembly returns false and keeps running.
    /// </summary>
    public static bool EnsureLoaded()
    {
        lock (s_load)
        {
            if (s_loaded)
            {
                return false;
            }

            // Claim the load before it starts. A lookup from the initializer enters this method
            // again on the same thread. Running the initializer from that lookup deadlocks.
            s_loaded = true;
            Assembly game;
            try
            {
                game = Assembly.Load("Aow.Game");
            }
            catch (Exception error) when (error is FileNotFoundException or FileLoadException or BadImageFormatException)
            {
                s_loaded = false;
                return false;
            }

            RuntimeHelpers.RunModuleConstructor(game.ManifestModule.ModuleHandle);
            return true;
        }
    }
}
