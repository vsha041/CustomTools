namespace PlainPaste.Tests;

public class KeyboardTests
{
    private static readonly Keys[][] HeldKeys =
    [
        [],
        [Keys.LControlKey],
        [Keys.RControlKey, Keys.LShiftKey],
        [Keys.LWin],
        [Keys.LMenu, Keys.RShiftKey],
        [Keys.LControlKey, Keys.LMenu, Keys.LShiftKey, Keys.RWin],
    ];

    [Test]
    public void TheAppSeesExactlyCtrlVAndTheHeldKeysAreRestored([ValueSource(nameof(HeldKeys))] Keys[] held)
    {
        var down = held.ToHashSet();
        var pressesOfV = 0;
        foreach (var (key, up) in Keyboard.PasteStrokes(held))
        {
            if (up)
            {
                Assert.That(down.Remove(key), Is.True, $"{key} is let go without being down");
                continue;
            }
            Assert.That(down.Add(key), Is.True, $"{key} is pressed while already down");
            if (key != Keys.V) continue;
            pressesOfV++;
            down.Remove(Keys.V);
            Assert.That(down, Is.SubsetOf(new[] { Keys.LControlKey, Keys.RControlKey }).And.Not.Empty);
            down.Add(Keys.V);
        }
        Assert.That(pressesOfV, Is.EqualTo(1));
        Assert.That(down, Is.EquivalentTo(held));
    }

    [TestCase(Keys.LWin)]
    [TestCase(Keys.LMenu)]
    public void WindowsAndAltNeverLookTappedOnTheirOwn(Keys held)
    {
        // Letting go of Win or Alt with nothing pressed in between opens Start or a menu.
        var strokes = Keyboard.PasteStrokes([held]);
        Assert.That(strokes[0].Key, Is.EqualTo(Keyboard.MaskKey), "before the key is let go");
        Assert.That(strokes[^1].Key, Is.EqualTo(Keyboard.MaskKey), "after it is pressed again");
    }
}
