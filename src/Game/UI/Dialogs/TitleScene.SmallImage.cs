using Aow.Game.Draw.Images;

namespace Aow.Game.UI.Dialogs;

// The scene is 480 rows high and stands in the middle of the image. On a lower image its edges are outside, so the
// spheres go up and the title goes down (issue 778).
public sealed partial class TitleScene
{
    /// <summary>The rows from the top of the spheres to the end of the scene. A press there counts for a sphere.</summary>
    private const int ButtonAreaHeight = 125;

    /// <summary>The name of a sphere stands this far below its top, under the pointed foot.</summary>
    private const int ButtonNameTop = 90;
    private const int ButtonNameHeight = 18;

    private const int LogoTopInScene = 10;
    private const int SmallLogoTop = 2;

    // The rows that the spheres stand higher than in the scene of 480 rows.
    private int ButtonLift { get; set; }

    private int ButtonTop => _sceneRectangle.Bottom - ButtonAreaHeight - ButtonLift;

    private int LogoTop() => Math.Max(SmallLogoTop, val2: _sceneRectangle.Top + LogoTopInScene);

    // The name of a sphere has to be on the image too. On a narrow one the last name, which has this middle, has no room
    // beside the version, so it stays above it (issue 788).
    private void LiftButtons(int imageHeight, int lastNameCenter)
    {
        int nameBottom = _sceneRectangle.Bottom - ButtonAreaHeight + ButtonNameTop + ButtonNameHeight;
        int lowestRow = imageHeight;
        if (UI.General is { Manager.IsSmallImage: true })
        {
            string lastName = UI.Engine.TranslateResourceString(TitleCaptions.TitleButtons[(int)TitleButton.Exit]);
            if (lastNameCenter + (_font.GetTextWidth(lastName) / 2) >= VersionLabel.AbsoluteLeft)
            {
                lowestRow = VersionLabel.AbsoluteTop;
            }
        }

        ButtonLift = Math.Max(0, val2: nameBottom - lowestRow);
    }

    // The pictures of the intro show together with the title, so on a small image they stand between it and the spheres.
    private int IntroCenter(int imageHeight)
        => UI.General is { Manager.IsSmallImage: true }
            ? (LogoTop() + ImageDraw.Required(TitleSceneImages, index: 3).Height + ButtonTop) / 2
            : imageHeight / 2;
}
