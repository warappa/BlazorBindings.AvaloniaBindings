using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using BlazorBindings.Benchmarks.ViewModels;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// The actions: those of the research (keystroke on the large page and on a form, scroll, data reload, building the
/// large page again, navigation), an unrelated property change (where XAML updates one binding and Razor re-renders the
/// page), and Blazor's own scenarios (lists of 10/100/1000 rows, inline vs. one component per row, reorder with and
/// without @key).
/// </summary>
public static class Actions
{
    public static IReadOnlyList<BenchmarkAction> All { get; } =
    [
        // The cheap actions run first: their plain numbers include the JIT warm-up of a fresh process (what a user meets
        // first; after build-dashboard most of the page's code would already be warm). Their ".warm" twins, measured
        // after all actions, show the steady state (Runner.WarmAction).
        Keystroke("keystroke-dashboard", "Type or delete one character in a bound TextBox on the large page", ShellPage.Dashboard, "note",
            v => v.Shell.Dashboard.Items[0].Scheduled[0].Note),
        Keystroke("keystroke-form", "Type or delete one character in a bound TextBox on a small form", ShellPage.Form, "form-name",
            v => v.Shell.Form.Name),
        Scroll(),
        new()
        {
            Name = "build-dashboard",
            Description = "Switch from the detail page to the large page, which is built anew",
            Prepare = v => v.ShowPage(ShellPage.Detail),
            Run = v => v.ShowPage(ShellPage.Dashboard),
            Check = v => Ui.Find<ScrollViewer>(v.Window, "dashboard") is null ? "the dashboard is not shown" : null,
        },
        new()
        {
            Name = "reload-data",
            Description = "Replace the large page's data with new objects of the same content",
            Setup = v => ShowFresh(v, ShellPage.Dashboard),
            Run = v => v.Shell.Dashboard.Reload(),
        },
        new()
        {
            Name = "unrelated-change",
            Description = "Change one view-model property shown by one TextBlock of the large page",
            Setup = v => ShowFresh(v, ShellPage.Dashboard),
            Run = v => v.Shell.Dashboard.Status = v.Shell.Dashboard.Status == "Ready" ? "Busy" : "Ready",
            Check = v => Ui.Get<TextBlock>(v.Window, "status").Text == v.Shell.Dashboard.Status ? null : "the status text was not updated",
        },
        new()
        {
            Name = "push-pop-detail",
            Description = "Push the detail page onto the navigation page and pop it again",
            Setup = v => ShowFresh(v, ShellPage.Dashboard),
            Run = v =>
            {
                v.PushDetail();
                Ui.Settle();
                v.PopDetail();
            },
        },
        ListFromBlank(10, ListMode.Inline),
        ListFromBlank(100, ListMode.Inline),
        ListFromBlank(1000, ListMode.Inline),
        ListFromBlank(1000, ListMode.Components),
        ListRotate(ListMode.Inline),
        ListRotate(ListMode.Keyed),
        ListReverse(ListMode.Inline),
        ListReverse(ListMode.Keyed),
    ];

    /// <summary>Builds the page anew (scrolled to the top, no state of an earlier action), the same way in both variants.</summary>
    private static void ShowFresh(IVariant variant, ShellPage page)
    {
        variant.ShowPage(page == ShellPage.Detail ? ShellPage.Form : ShellPage.Detail);
        Ui.Settle();
        variant.ShowPage(page);
    }

    private static BenchmarkAction Keystroke(string name, string description, ShellPage page, string tag, Func<IVariant, string> boundValue)
    {
        var typed = new Dictionary<IVariant, bool>();
        var before = new Dictionary<IVariant, string>();
        return new()
        {
            Name = name,
            Description = description,
            Warm = true,
            Setup = v =>
            {
                ShowFresh(v, page);
                typed[v] = false;
            },

            // Avalonia has one keyboard device for all windows: focus before every sample (untimed), not once.
            Prepare = v =>
            {
                v.Window.Activate();
                var textBox = Ui.Get<TextBox>(v.Window, tag);
                textBox.Focus();
                textBox.CaretIndex = textBox.Text?.Length ?? 0;
            },
            Run = v =>
            {
                before[v] = boundValue(v);

                // Alternating, so the text doesn't grow: type "x", then delete it.
                if (typed[v])
                {
                    v.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
                    v.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
                }
                else
                {
                    v.Window.KeyTextInput("x");
                }

                typed[v] = !typed[v];
            },
            Check = v => boundValue(v) != before[v] ? null
                : $"the keystroke did not reach the view model (value: '{boundValue(v)}', focused: {v.Window.FocusManager?.GetFocusedElement()?.GetType().Name ?? "nothing"}, text box: '{Ui.Get<TextBox>(v.Window, tag).Text}')",
        };
    }

    private static BenchmarkAction Scroll()
    {
        var offsets = new Dictionary<IVariant, (double Y, double Step)>();
        return new()
        {
            Name = "scroll-40px",
            Warm = true,
            Description = "Scroll the large page by 40 px (down to 400 px, then back up)",
            Setup = v =>
            {
                ShowFresh(v, ShellPage.Dashboard);
                offsets[v] = (0, 40);
            },
            Run = v =>
            {
                var (y, step) = offsets[v];
                if (y + step is > 400 or < 0)
                    step = -step;

                y += step;
                offsets[v] = (y, step);
                Ui.Get<ScrollViewer>(v.Window, "dashboard").Offset = new Vector(0, y);
            },
            Check = v => Ui.Get<ScrollViewer>(v.Window, "dashboard").Offset.Y == offsets[v].Y ? null : "the page did not scroll",
        };
    }

    private static BenchmarkAction ListFromBlank(int rows, ListMode mode)
    {
        IReadOnlyList<ListRow> pending = [];
        return new()
        {
            Name = $"list-{mode.ToString().ToLowerInvariant()}-{rows}",
            Description = $"Render {rows} rows ({mode}) into an empty list (Razor only, Blazor's render-list benchmark)",
            Twin = false,
            Setup = v =>
            {
                ShowFresh(v, ShellPage.List);
                v.Shell.List.Mode = mode;
            },
            Prepare = v =>
            {
                v.Shell.List.Rows = [];
                pending = ListViewModel.CreateRows(rows);
            },
            Run = v => v.Shell.List.Rows = pending,
            Check = v => Ui.Get<StackPanel>(v.Window, "list").Children.Count == rows ? null : "the rows were not rendered",
        };
    }

    private static BenchmarkAction ListReverse(ListMode mode) => new()
    {
        Name = $"list-reverse-{mode.ToString().ToLowerInvariant()}-100",
        Description = $"Reverse 100 rows, like a sort toggle ({mode}; Razor only)",
        Twin = false,
        Setup = v =>
        {
            ShowFresh(v, ShellPage.List);
            v.Shell.List.Mode = mode;
            v.Shell.List.Rows = ListViewModel.CreateRows(100);
        },
        Run = v => v.Shell.List.Reverse(),
    };

    private static BenchmarkAction ListRotate(ListMode mode) => new()
    {
        Name = $"list-rotate-{mode.ToString().ToLowerInvariant()}-100",
        Description = $"Move every one of 100 rows by one position ({mode}; Razor only)",
        Twin = false,
        Setup = v =>
        {
            ShowFresh(v, ShellPage.List);
            v.Shell.List.Mode = mode;
            v.Shell.List.Rows = ListViewModel.CreateRows(100);
        },
        Run = v => v.Shell.List.Rotate(),
    };
}
