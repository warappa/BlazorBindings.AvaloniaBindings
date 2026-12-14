using Avalonia.Collections;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Transformation;
using BlazorBindings.AvaloniaBindings;

namespace BlazorBindings.UnitTests;

public class ParameterEqualityTests
{
    [AvaloniaTest]
    public void EqualContentOfValueComparedTypesIsEqual()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ParameterEquality.AreEqual(new AC.ColumnDefinitions("*,Auto,48"), new AC.ColumnDefinitions("*,Auto,48")), Is.True);
            Assert.That(ParameterEquality.AreEqual(new AC.RowDefinitions("Auto,*"), new AC.RowDefinitions("Auto,*")), Is.True);
            Assert.That(ParameterEquality.AreEqual(new AvaloniaList<double> { 6, 4 }, new AvaloniaList<double> { 6, 4 }), Is.True);
            Assert.That(ParameterEquality.AreEqual(new Avalonia.Points { new(0, 0), new(1, 2) }, new Avalonia.Points { new(0, 0), new(1, 2) }), Is.True);
            Assert.That(ParameterEquality.AreEqual(new SolidColorBrush(Colors.Red, 0.5), new SolidColorBrush(Colors.Red, 0.5)), Is.True);
            Assert.That(ParameterEquality.AreEqual(new ImmutableSolidColorBrush(Colors.Red), new ImmutableSolidColorBrush(Colors.Red)), Is.True);
            Assert.That(ParameterEquality.AreEqual(TransformOperations.Parse("rotate(-90deg)"), TransformOperations.Parse("rotate(-90deg)")), Is.True);
        });
    }

    [AvaloniaTest]
    public void DifferentContentIsNotEqual()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ParameterEquality.AreEqual(new AC.ColumnDefinitions("*,Auto"), new AC.ColumnDefinitions("*,2*")), Is.False);
            Assert.That(ParameterEquality.AreEqual(new AC.ColumnDefinitions("*,Auto"), new AC.ColumnDefinitions("*,Auto,*")), Is.False);
            Assert.That(ParameterEquality.AreEqual(
                new AC.ColumnDefinitions { new AC.ColumnDefinition { MinWidth = 10 } },
                new AC.ColumnDefinitions { new AC.ColumnDefinition { MinWidth = 20 } }), Is.False);
            Assert.That(ParameterEquality.AreEqual(
                new AC.RowDefinitions { new AC.RowDefinition { SharedSizeGroup = "a" } },
                new AC.RowDefinitions { new AC.RowDefinition { SharedSizeGroup = "b" } }), Is.False);
            Assert.That(ParameterEquality.AreEqual(new AvaloniaList<double> { 6, 4 }, new AvaloniaList<double> { 6, 5 }), Is.False);
            Assert.That(ParameterEquality.AreEqual(new SolidColorBrush(Colors.Red), new SolidColorBrush(Colors.Blue)), Is.False);
            Assert.That(ParameterEquality.AreEqual(new SolidColorBrush(Colors.Red, 1), new SolidColorBrush(Colors.Red, 0.5)), Is.False);
            Assert.That(ParameterEquality.AreEqual(TransformOperations.Parse("rotate(-90deg)"), TransformOperations.Parse("rotate(90deg)")), Is.False);
        });
    }

    [AvaloniaTest]
    public void IdentityMattersForMixedOrTransformedBrushes()
    {
        // A mutable brush and an immutable one behave differently (a mutable one can be animated), and a brush with a
        // transform is compared by reference: replacing them is the safe choice.
        Assert.That(ParameterEquality.AreEqual(new SolidColorBrush(Colors.Red), new ImmutableSolidColorBrush(Colors.Red)), Is.False);
        Assert.That(ParameterEquality.AreEqual(
            new SolidColorBrush(Colors.Red) { Transform = new RotateTransform(45) },
            new SolidColorBrush(Colors.Red) { Transform = new RotateTransform(45) }), Is.False);
    }

    [AvaloniaTest]
    public void OtherReferenceTypesAreComparedByReference()
    {
        var flyout = new AC.Flyout();
        Assert.That(ParameterEquality.AreEqual(flyout, flyout), Is.True);
        Assert.That(ParameterEquality.AreEqual(new AC.Flyout(), new AC.Flyout()), Is.False);
        Assert.That(ParameterEquality.AreEqual(new Avalonia.Animation.Transitions(), new Avalonia.Animation.Transitions()), Is.False);
    }

    [AvaloniaTest]
    public void PrimitivesStringsStructsAndNull()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ParameterEquality.AreEqual("a", new string('a', 1)), Is.True);
            Assert.That(ParameterEquality.AreEqual(new Avalonia.Thickness(4), new Avalonia.Thickness(4)), Is.True);
            Assert.That(ParameterEquality.AreEqual(4.0, 4.0), Is.True);
            Assert.That(ParameterEquality.AreEqual(null, null), Is.True);
            Assert.That(ParameterEquality.AreEqual(null, "a"), Is.False);
            Assert.That(ParameterEquality.AreEqual("a", null), Is.False);
        });
    }

    [AvaloniaTest]
    public void TypedValueOverloadAgreesWithTheObjectOverload()
    {
        double? none = null;
        Assert.Multiple(() =>
        {
            Assert.That(ParameterEquality.AreEqualValue<double>(4.0, 4.0), Is.True);
            Assert.That(ParameterEquality.AreEqualValue<double>(4.0, 5.0), Is.False);
            Assert.That(ParameterEquality.AreEqualValue<double>(double.NaN, double.NaN), Is.True, "NaN, as object.Equals compares it");
            Assert.That(ParameterEquality.AreEqualValue(none, null), Is.True);
            Assert.That(ParameterEquality.AreEqualValue(none, 4.0), Is.False);
            Assert.That(ParameterEquality.AreEqualValue<double>(4.0, null), Is.False);
            Assert.That(ParameterEquality.AreEqualValue<AC.Dock>(AC.Dock.Top, AC.Dock.Top), Is.True);
            Assert.That(ParameterEquality.AreEqualValue<AC.Dock>(AC.Dock.Top, AC.Dock.Left), Is.False);
            Assert.That(ParameterEquality.AreEqualValue<Avalonia.Thickness>(new Avalonia.Thickness(4, 2), new Avalonia.Thickness(4, 2)), Is.True);
        });
    }

    [AvaloniaTest]
    public void TypedUnionOverloadComparesTheContainedValues()
    {
        BrushValue? none = null;
        Assert.Multiple(() =>
        {
            Assert.That(ParameterEquality.AreEqualUnion<BrushValue>("Red", (BrushValue)"Red"), Is.True);
            Assert.That(ParameterEquality.AreEqualUnion<BrushValue>("Red", (BrushValue)"Blue"), Is.False);
            Assert.That(ParameterEquality.AreEqualUnion<BrushValue>(new SolidColorBrush(Colors.Red), (BrushValue)new SolidColorBrush(Colors.Red)), Is.True,
                "brushes keep their value comparison inside a union");
            Assert.That(ParameterEquality.AreEqualUnion<BrushValue>("Red", (BrushValue)new SolidColorBrush(Colors.Red)), Is.False,
                "the string form and a native value are different values");
            Assert.That(ParameterEquality.AreEqualUnion<ThicknessValue>(new Avalonia.Thickness(4), (ThicknessValue)new Avalonia.Thickness(4)), Is.True);
            Assert.That(ParameterEquality.AreEqualUnion<ThicknessValue>("4", (ThicknessValue)"4"), Is.True);
            Assert.That(ParameterEquality.AreEqualUnion(none, null), Is.True);
            Assert.That(ParameterEquality.AreEqualUnion(none, (BrushValue)"Red"), Is.False);
            Assert.That(ParameterEquality.AreEqualUnion<BrushValue>("Red", null), Is.False);
        });
    }

    [AvaloniaTest]
    public void TypedOverloadsAllocateNothing()
    {
        // Generated components pass the stored value typed: the comparison must not box it (it runs for every
        // parameter of every render). The new values arrive boxed from Blazor already, as here.
        double? number = 4.0;
        object newNumber = 4.0;
        ThicknessValue? margin = new Avalonia.Thickness(4);
        object newMargin = (ThicknessValue)new Avalonia.Thickness(4);
        BrushValue? brush = "Red";
        object newBrush = (BrushValue)"Red";

        for (var i = 0; i < 100; i++)
        {
            ParameterEquality.AreEqualValue(number, newNumber);
            ParameterEquality.AreEqualUnion(margin, newMargin);
            ParameterEquality.AreEqualUnion(brush, newBrush);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            ParameterEquality.AreEqualValue(number, newNumber);
            ParameterEquality.AreEqualUnion(margin, newMargin);
            ParameterEquality.AreEqualUnion(brush, newBrush);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
