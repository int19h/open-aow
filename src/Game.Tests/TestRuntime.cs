using System.Runtime.CompilerServices;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

internal static class TestRuntime
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        ProcessSafety.Initialize();
        DelphiStrings.StrictStrings = true;
        // The suite stays in English. A test that wants the device sets the tag and puts this one back.
        LocalizationLanguage.DeviceTagForTests = LocalizationLanguage.English;
    }
}
