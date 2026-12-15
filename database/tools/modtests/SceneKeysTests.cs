using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// THE SCENE CUES BY THE GAME'S MESSAGE (all the game's languages, 2026-12-10): a cue waited for a piece of an ENGLISH line; its key is the
// message name and page the line comes from ("MSG_001_0_0#0", database\gamedata\scene_keys.txt), the same in every language. A keyed cue
// fires on its key in any language; its English text still fires it in English (English is never worse); an unkeyed cue is English-only.
public class SceneKeysTests
{
    private static SceneScript.Anchor Before(string line, string say, params string[] keys) => new(line, say, true, keys.Length > 0 ? keys : null);

    [Fact]
    public void OnLine_MatchesByKey_InAnyText()
    {
        var a = new List<SceneScript.Anchor> { Before("There you are", "On the rooftop.", "MSG_001_0_0#0") };
        var (ahead, _, next) = SceneScript.OnLine(a, 0, "Ah, t'es là.", "MSG_001_0_0#0", textFallback: false, null);
        Assert.Equal(new[] { "On the rooftop." }, ahead);
        Assert.Equal(1, next);
    }

    [Fact]
    public void OnLine_KeyMismatch_OutsideEnglish_DoesNotMatch()
    {
        var a = new List<SceneScript.Anchor> { Before("There you are", "On the rooftop.", "MSG_001_0_0#0") };
        var (ahead, _, next) = SceneScript.OnLine(a, 0, "There you are, finally.", "MSG_002_0_0#0", textFallback: false, null);
        Assert.Empty(ahead);
        Assert.Equal(0, next);
    }

    // English matches by text only: a key names a line only inside its own event's file ("MSG_000_0_0#0" is 786 anchors' key), so the
    // next event's first line, keyed like an anchor of the scene before, must not set off that anchor's cue (review, 2026-12-11).
    [Fact]
    public void OnLine_SameKeyOtherText_English_DoesNotMatch()
    {
        var a = new List<SceneScript.Anchor> { Before("There you are", "On the rooftop.", "MSG_001_0_0#0") };
        var (ahead, _, next) = SceneScript.OnLine(a, 0, "A line of the next event.", "MSG_001_0_0#0", textFallback: true, null);
        Assert.Empty(ahead);
        Assert.Equal(0, next);
    }

    [Fact]
    public void OnLine_KeyMismatch_English_TextStillMatches()
    {
        var a = new List<SceneScript.Anchor> { Before("There you are", "On the rooftop.", "MSG_001_0_0#0") };
        var (ahead, _, _) = SceneScript.OnLine(a, 0, "There you are, finally.", "MSG_002_0_0#0", textFallback: true, null);
        Assert.Equal(new[] { "On the rooftop." }, ahead);
    }

    [Fact]
    public void OnLine_KeylessAnchor_SilentOutsideEnglish()
    {
        var a = new List<SceneScript.Anchor> { Before("Focus", "He narrows his eyes.") };
        var (ahead, _, _) = SceneScript.OnLine(a, 0, "Focus", "MSG_009_0_0#0", textFallback: false, null);
        Assert.Empty(ahead);
    }

    [Fact]
    public void OnLine_KeylessAnchor_TextInEnglish()
    {
        var a = new List<SceneScript.Anchor> { Before("Focus", "He narrows his eyes.") };
        var (ahead, _, _) = SceneScript.OnLine(a, 0, "Focus...", null, textFallback: true, null);
        Assert.Equal(new[] { "He narrows his eyes." }, ahead);
    }

    [Fact]
    public void OnLine_AnyOfSeveralKeys()   // the twins' same line in two messages (F010_003's bed)
    {
        var a = new List<SceneScript.Anchor> { Before("What are you doing, Inmate?", "He lies back.", "BED_mes01#0", "BED_mes01_no_motion#0") };
        var (ahead, _, _) = SceneScript.OnLine(a, 0, "Que fais-tu, détenu ?", "BED_mes01_no_motion#0", textFallback: false, null);
        Assert.Equal(new[] { "He lies back." }, ahead);
    }

    [Fact]
    public void OnLineHeld_ByKey()
    {
        var a = new List<SceneScript.Anchor> { new("What are you doing, Inmate?", "The screen goes dark.", false, new[] { "BED_mes01#0" }) };
        var (_, after, next) = SceneScript.OnLineHeld(a, 0, "Que fais-tu, détenu ?", "BED_mes01#0", textFallback: false, null, windowReopened: false);
        Assert.Equal("The screen goes dark.", after);
        Assert.Equal(1, next);
    }

    private const string Keys = "# a comment\nE124_001\tThere you are\t0\tMSG_001_0_0#0\nF010_003\tWhat are you doing, Inmate?\t0\tBED_mes01#0,BED_mes01_no_motion#0\n"
                              + "F010_003\tWhat are you doing, Inmate?\t1\tBED_mes01#0\n";

    [Fact]
    public void ParseKeys_TheGeneratedRows()
    {
        var k = SceneKeys.Parse(Keys);
        Assert.Equal(new[] { "MSG_001_0_0#0" }, k[("E124_001", "There you are", 0)]);
        Assert.Equal(new[] { "BED_mes01#0", "BED_mes01_no_motion#0" }, k[("F010_003", "What are you doing, Inmate?", 0)]);
        Assert.Equal(3, k.Count);
    }

    [Fact]
    public void Attach_ByStemTextAndOccurrence()
    {
        var k = SceneKeys.Parse(Keys);
        var anchors = new List<SceneScript.Anchor>
        {
            new("What are you doing, Inmate?", "Sits.", true), new("What are you doing, Inmate?", "Dark.", false), new("I feel like I", "Light.", true),
        };
        var keyed = SceneKeys.Attach("F010_003", anchors, k);
        Assert.Equal(new[] { "BED_mes01#0", "BED_mes01_no_motion#0" }, keyed[0].Keys);
        Assert.Equal(new[] { "BED_mes01#0" }, keyed[1].Keys);                 // the second occurrence takes its own row
        Assert.Null(keyed[2].Keys);                                              // no row: English text only
        Assert.Null(SceneKeys.Attach("E124_001", new List<SceneScript.Anchor> { new("There you are!", "X", true) }, k)[0].Keys);   // edited text: no stale key
    }

    [Fact]
    public void Attach_CountsOccurrencesAcrossSections()   // a moments file's sections are parsed one by one; the count runs file-wide
    {
        var k = SceneKeys.Parse(Keys);
        var seen = new Dictionary<string, int>();
        var first = SceneKeys.Attach("F010_003", new List<SceneScript.Anchor> { new("What are you doing, Inmate?", "Sits.", true) }, k, seen);
        var second = SceneKeys.Attach("F010_003", new List<SceneScript.Anchor> { new("What are you doing, Inmate?", "Dark.", false) }, k, seen);
        Assert.Equal(2, first[0].Keys!.Length);
        Assert.Equal(new[] { "BED_mes01#0" }, second[0].Keys);
    }
}
