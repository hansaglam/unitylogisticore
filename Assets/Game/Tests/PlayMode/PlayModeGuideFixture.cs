using LogistiCore.UI;
using NUnit.Framework;

/// <summary>
/// Play Mode runs drive the screens directly; the first-run guide must not open over them. Before the run the
/// guide is marked seen on this machine, and afterwards the previous preference is restored.
/// No namespace: NUnit runs it once around every play-mode test in the assembly.
/// </summary>
[SetUpFixture]
public sealed class PlayModeGuideFixture
{
    bool _wasSeen;

    [OneTimeSetUp]
    public void HideGuide()
    {
        _wasSeen = AppTutorial.HasSeen();
        AppTutorial.MarkSeen();
    }

    [OneTimeTearDown]
    public void RestoreGuide()
    {
        if (!_wasSeen)
            AppTutorial.ResetSeen();
    }
}
