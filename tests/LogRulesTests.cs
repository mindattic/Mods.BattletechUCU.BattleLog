using System.Collections.Generic;
using Mods.BattletechUCU.BattleLog;
using NUnit.Framework;

public class LogRulesTests
{
    [Test]
    public void OwnersExampleReadsAsWritten()
    {
        Assert.That(LogRules.ShotLine("Griffin", "LeftArm", "PPC", 0.77f, "Commando", 1, 1, "CenterTorso"),
            Is.EqualTo("Griffin fires Left Arm-mounted PPC with 77% hit chance and strikes Commando in Center Torso."));
        Assert.That(LogRules.DamageLine("Commando", "energy", new[] { new KeyValuePair<string, float>("CenterTorso", 331) }, false),
            Is.EqualTo("Commando receives 331 energy weapon damage to Center Torso."));
    }

    [Test]
    public void MissesAndVolleys()
    {
        Assert.That(LogRules.ShotLine("Griffin", null, "PPC", 0.5f, "Commando", 1, 0, null), Is.EqualTo("Griffin fires PPC with 50% hit chance and misses Commando."));
        Assert.That(LogRules.ShotLine("Atlas", "LeftTorso", "LRM 20", 0.62f, "Commando", 20, 14, "LeftTorso"),
            Is.EqualTo("Atlas fires Left Torso-mounted LRM 20 with 62% hit chance at Commando: 14 of 20 strike."));
        Assert.That(LogRules.ShotLine("Atlas", null, "SRM 6", null, "Locust", 6, 0, null), Is.EqualTo("Atlas fires SRM 6 and misses Locust with all 6 shots."));
    }

    [Test]
    public void DamageSpreadAndStray()
    {
        var parts = new[] { new KeyValuePair<string, float>("LeftTorso", 16), new KeyValuePair<string, float>("CenterTorsoRear", 24.5f) };
        Assert.That(LogRules.DamageLine("Commando", "missile", parts, false), Is.EqualTo("Commando receives 40.5 missile weapon damage: Left Torso 16, Center Torso (rear) 24.5."));
        Assert.That(LogRules.DamageLine("Locust", null, new[] { new KeyValuePair<string, float>("LeftLeg", 4) }, true), Is.EqualTo("Stray shot: Locust receives 4 damage to Left Leg."));
        Assert.That(LogRules.DamageLine("Locust", null, new KeyValuePair<string, float>[0], false), Is.Null);
    }

    [Test]
    public void MovesOrdersMeleeAndNotices()
    {
        Assert.That(LogRules.MoveLine("Griffin", Move.Sprint, 141.6f), Is.EqualTo("Griffin sprints 142 m."));
        Assert.That(LogRules.MoveLine("Atlas", Move.Close, 80, "Commando"), Is.EqualTo("Atlas closes 80 m on Commando."));
        Assert.That(LogRules.OrderLine("Atlas", Order.SensorLock, "Commando"), Is.EqualTo("Atlas sensor-locks Commando."));
        Assert.That(LogRules.MeleeLine("Atlas", "Punch", null, 0.85f, "Commando", true, "LeftArm"), Is.EqualTo("Atlas punches Commando with 85% hit chance and strikes Left Arm."));
        Assert.That(LogRules.MeleeLine("Atlas", "DFA", null, null, "Commando", false, null), Is.EqualTo("Atlas drops on Commando (Death From Above) and misses."));
        Assert.That(LogRules.StatusLine("Commando", "LEFT ARM DESTROYED"), Is.EqualTo("Commando: Left arm destroyed."));
        Assert.That(LogRules.StatusLine("Atlas", "EVASIVE +2"), Is.EqualTo("Atlas: Evasive +2"));
        Assert.That(LogRules.TargetLine("Gideonkain's Griffin", "Commando", 4, "CenterTorso", true),
            Is.EqualTo("Gideonkain's Griffin targets Commando with 4 weapons, aiming at the Center Torso (Precision Strike)."));
    }

    [Test]
    public void NewestOnTopOlderFadeToNothingAtTheBottom()
    {
        Assert.That(LogRules.Fade(-10, 20, 200), Is.EqualTo(1), "the newest line, at the top, is solid");
        Assert.That(LogRules.Fade(90, 20, 200), Is.EqualTo(1), "halfway down: still solid");
        Assert.That(LogRules.Fade(165, 20, 200), Is.EqualTo(0.5f).Within(0.001), "in the bottom quarter: fading");
        Assert.That(LogRules.Fade(190, 20, 200), Is.EqualTo(0), "at the bottom edge: transparent");
        Assert.That(LogRules.Fade(250, 20, 200), Is.EqualTo(0), "past the bottom: trimmed");
    }

    [Test]
    public void TheFadeZoneFollowsTheWindowHeight()
    {
        Assert.That(LogRules.FadeZone(20, 800), Is.EqualTo(200), "a tall window fades over its bottom quarter");
        Assert.That(LogRules.FadeZone(20, 100), Is.EqualTo(40), "a short one over at least two lines");
        Assert.That(LogRules.FadeZone(20, 30), Is.EqualTo(30), "never more than the window");
        Assert.That(LogRules.Fade(590, 20, 800), Is.EqualTo(1), "tall window: solid just above the zone");
        Assert.That(LogRules.Fade(690, 20, 800), Is.EqualTo(0.5f).Within(0.001), "tall window: half way through the zone");
    }

    [Test]
    public void TheExportIsTheWholeBattleOldestFirst()
    {
        var lines = new System.Collections.Generic.List<Entry> { new Entry { Text = "Round 1" }, new Entry { Text = "Locust sprints 168 m." }, new Entry { Text = "Round 2" } };
        var when = new System.DateTime(2026, 12, 10, 21, 5, 33);
        Assert.That(LogRules.ExportFileName(when), Is.EqualTo("Battle Log 2026-12-10 21-05-33.txt"));
        string text = LogRules.ExportText(lines, when, "2.4.5-5B");
        Assert.That(text, Does.StartWith("BATTLE LOG (BattletechUCU BattleLog v2.4.5-5B)\r\nExported 2026-12-10 21:05:33, 3 lines\r\n"));
        Assert.That(text.IndexOf("Round 1"), Is.LessThan(text.IndexOf("Locust")));
        Assert.That(text.IndexOf("Locust"), Is.LessThan(text.IndexOf("Round 2")));
    }

    [Test]
    public void TheScrollBarCoversTheWholeBattle()
    {
        Assert.That(LogRules.Thumb(200, 200, 100, 0, 20), Is.EqualTo((0f, 200f)), "everything fits: the thumb fills the track");
        var newest = LogRules.Thumb(200, 200, 2000, 0, 20);
        Assert.That(newest.top, Is.EqualTo(0), "at the newest line the thumb is at the top");
        Assert.That(newest.height, Is.EqualTo(20).Within(0.001));
        var oldest = LogRules.Thumb(200, 200, 2000, 1800, 20);
        Assert.That(oldest.top + oldest.height, Is.EqualTo(200).Within(0.001), "scrolled to the first line: the thumb is at the bottom");
        Assert.That(LogRules.ScrollFor(180, 200, 20, 200, 2000), Is.EqualTo(1800).Within(0.001), "dragging the thumb down reaches the first line");
        Assert.That(LogRules.Thumb(200, 200, 100000, 0, 20).height, Is.EqualTo(20), "a long battle keeps a thumb you can grab");
    }

    [Test]
    public void BookKeepsTheNewestAndSkipsRepeatedNotices()
    {
        var book = new LogBook { Max = 3 };
        foreach (string s in new[] { "a", "b", "b", "c", "d" }) book.Add(s, skipRepeat: true);
        Assert.That(book.Snapshot().ConvertAll(e => e.Text), Is.EqualTo(new[] { "b", "c", "d" }));
    }

    [Test]
    public void BookKeepsRepeatedShots()
    {
        var book = new LogBook();
        foreach (string s in new[] { "Atlas fires Medium Laser at Jenner: miss", "Atlas fires Medium Laser at Jenner: miss" }) book.Add(s);
        Assert.That(book.Snapshot().Count, Is.EqualTo(2), "two identical shots are two lines");
    }

    [Test]
    public void RulesPopupExplainsTheWindowWithoutKeys()
    {
        var r = LogRules.RulesPopup("2.4.4-5B");
        Assert.That(r.title, Is.EqualTo("BATTLE LOG v2.4.4-5B"));
        Assert.That(r.text, Does.Contain("mouse wheel"));
        Assert.That(r.text, Does.Contain("Drag"));
        Assert.That(r.text, Does.Not.Match(@"\b(F\d+|PageUp|PageDown|Ctrl|Shift|press)\b"));
    }
}
