using BlazorBindings.AvaloniaBindings;

namespace BlazorBindings.UnitTests;

public class AttachedPropertyConvertValueTests
{
    [Flags]
    public enum TestFlags
    {
        None = 0,
        A = 1,
        B = 2,
    }

    [Test]
    public void ValueOfTargetTypeIsUsedAsIs()
    {
        var brush = Avalonia.Media.Brushes.Red; // an implementation of IBrush, not IConvertible
        Assert.That(AttachedPropertyRegistry.ConvertValue<Avalonia.Media.IBrush>(brush), Is.SameAs(brush));

        var control = new object();
        Assert.That(AttachedPropertyRegistry.ConvertValue<object>(control), Is.SameAs(control));
    }

    [Test]
    public void EnumFromString()
    {
        Assert.That(AttachedPropertyRegistry.ConvertValue<Avalonia.Controls.Dock>("Top"), Is.EqualTo(Avalonia.Controls.Dock.Top));
        Assert.That(AttachedPropertyRegistry.ConvertValue<Avalonia.Controls.Dock>("top"), Is.EqualTo(Avalonia.Controls.Dock.Top));
        Assert.That(AttachedPropertyRegistry.ConvertValue<TestFlags>("A, B"), Is.EqualTo(TestFlags.A | TestFlags.B));
    }

    [Test]
    public void NullableTargets()
    {
        Assert.That(AttachedPropertyRegistry.ConvertValue<Avalonia.Controls.Dock?>("Top"), Is.EqualTo(Avalonia.Controls.Dock.Top));
        Assert.That(AttachedPropertyRegistry.ConvertValue<Avalonia.Controls.Dock?>(Avalonia.Controls.Dock.Top), Is.EqualTo(Avalonia.Controls.Dock.Top));
        Assert.That(AttachedPropertyRegistry.ConvertValue<bool?>(null), Is.Null);
        Assert.That(AttachedPropertyRegistry.ConvertValue<bool?>("true"), Is.True);
        Assert.That(AttachedPropertyRegistry.ConvertValue<string>(null), Is.Null);
    }

    [Test]
    public void NumbersUseInvariantCulture()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-AT");
        try
        {
            Assert.That(AttachedPropertyRegistry.ConvertValue<double>("1.5"), Is.EqualTo(1.5));
            Assert.That(AttachedPropertyRegistry.ConvertValue<int>(2L), Is.EqualTo(2));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Test]
    public void NullForValueTypeThrows()
    {
        Assert.Throws<InvalidCastException>(() => AttachedPropertyRegistry.ConvertValue<int>(null));
    }
}
