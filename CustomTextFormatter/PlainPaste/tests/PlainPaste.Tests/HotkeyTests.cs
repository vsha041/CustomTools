using System.Reflection;

namespace PlainPaste.Tests;

public class HotkeyTests
{
    [Test]
    public void EveryKeyWithEveryModifierSurvivesBeingWrittenAndRead()
    {
        foreach (var (key, _) in KeyNames.All)
        {
            for (var modifiers = 0; modifiers < 16; modifiers++)
            {
                var hotkey = new Hotkey((Modifiers)modifiers, key);
                Assert.That(Hotkey.TryParse(hotkey.ToString(), out var read), Is.True, hotkey.ToString());
                Assert.That(read, Is.EqualTo(hotkey));
            }
        }
    }

    [TestCase("win+v", Modifiers.Win, Keys.V)]
    [TestCase(" Shift + Ctrl + F9 ", Modifiers.Ctrl | Modifiers.Shift, Keys.F9)]
    public void ReadingIsForgiving(string text, object modifiers, Keys key)
    {
        Assert.That(Hotkey.TryParse(text, out var hotkey), Is.True);
        Assert.That(hotkey, Is.EqualTo(new Hotkey((Modifiers)modifiers, key)));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Ctrl")]
    [TestCase("Ctrl+")]
    [TestCase("Hyper+V")]
    [TestCase("Ctrl+Banana")]
    public void NonsenseIsRejected(string? text) => Assert.That(Hotkey.TryParse(text, out _), Is.False);

    [TestCase("Ctrl+V")]
    [TestCase("Ctrl+Win+V")]
    [TestCase("Win+L")]
    [TestCase("Ctrl+Alt+Delete")]
    public void HotkeysThatCannotWorkAreBlocked(string text)
    {
        Hotkey.TryParse(text, out var hotkey);
        Assert.That(HotkeyRules.BlockReason(hotkey), Is.Not.Null);
    }

    [Test]
    public void TheDefaultIsWinYWhichNeedsNoWarningUnlikeWinV()
    {
        Assert.That(Hotkey.Default, Is.EqualTo(new Hotkey(Modifiers.Win, Keys.Y)));
        Assert.That(HotkeyRules.BlockReason(Hotkey.Default), Is.Null);
        Assert.That(HotkeyRules.Warnings(Hotkey.Default, paste: true), Is.Empty);
        Assert.That(HotkeyRules.Warnings(new Hotkey(Modifiers.Win, Keys.V), paste: true),
            Has.One.Contains("clipboard history"));
    }

    [TestCase("X", true)]
    [TestCase("Shift+X", true)]
    [TestCase("Shift+;", true)]
    [TestCase("Ctrl+Shift+X", false)]
    [TestCase("F9", false)]
    public void WarnsAboutKeysUsedForTyping(string text, bool expected)
    {
        Hotkey.TryParse(text, out var hotkey);
        Assert.That(HotkeyRules.Warnings(hotkey, true).Any(w => w.Contains("typing")), Is.EqualTo(expected));
    }

    [Test]
    public void WarnsAboutAltAloneOnlyWhenPasting()
    {
        var hotkey = new Hotkey(Modifiers.Alt, Keys.F9);
        Assert.That(HotkeyRules.Warnings(hotkey, paste: true), Is.Not.Empty);
        Assert.That(HotkeyRules.Warnings(hotkey, paste: false), Is.Empty);
    }

    [Test]
    public void EveryCommonUseIsWrittenTheWayHotkeysAreWritten()
    {
        // A key such as "Win+Shift+S" in the table would never match, because it is written "Shift+Win+S".
        var field = typeof(HotkeyRules).GetField("CommonUses", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (var text in ((Dictionary<string, string>)field.GetValue(null)!).Keys)
        {
            Assert.That(Hotkey.TryParse(text, out var hotkey), Is.True, text);
            Assert.That(hotkey.ToString(), Is.EqualTo(text));
        }
    }
}
