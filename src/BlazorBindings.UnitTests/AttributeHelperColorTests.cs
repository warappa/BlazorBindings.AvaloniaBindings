using Avalonia.Media;
using BlazorBindings.AvaloniaBindings.Elements;

namespace BlazorBindings.UnitTests;

public class AttributeHelperColorTests
{
    // Hex parsing must stay what ColorToHexConverter (Avalonia.Controls.ColorPicker) accepted before the
    // dependency was dropped: optional '#', surrounding whitespace.
    [TestCase("#FF0000", "#FFFF0000")]
    [TestCase("FF0000", "#FFFF0000")]
    [TestCase("#80FF0000", "#80FF0000")]
    [TestCase("80FF0000", "#80FF0000")]
    [TestCase("#F00", "#FFFF0000")]
    [TestCase("F00", "#FFFF0000")]
    [TestCase("#8F00", "#88FF0000")]
    [TestCase(" #FF0000 ", "#FFFF0000")]
    // Named and functional colors, like in XAML.
    [TestCase("Red", "#FFFF0000")]
    [TestCase("rgb(1,2,3)", "#FF010203")]
    public void ParsesColorStrings(string value, string expected)
    {
        Assert.That(AttributeHelper.GetColor(value), Is.EqualTo(Color.Parse(expected)));
    }

    [TestCase("")]
    [TestCase("nonsense")]
    [TestCase("#GG0000")]
    public void InvalidColorStringIsDefault(string value)
    {
        Assert.That(AttributeHelper.GetColor(value), Is.EqualTo(default(Color)));
    }

    [Test]
    public void ColorAndNullPassThrough()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AttributeHelper.GetColor(Colors.Blue), Is.EqualTo(Colors.Blue));
            Assert.That(AttributeHelper.GetColor(null!), Is.EqualTo(default(Color)));
        });
    }
}
