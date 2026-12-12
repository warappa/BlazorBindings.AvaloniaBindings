---
name: wrap-third-party-control
description: Hand-write a Blazor component wrapper for a third-party or app-specific (custom) Avalonia control so it can be used in .razor files with BlazorBindings.AvaloniaBindings - parameters, events, RenderFragment/template properties and attached properties. Use when the control does not ship with Avalonia itself, or when explaining to users how to blazorize their own controls.
license: MIT
---

# Hand-write a wrapper for a 3rd-party / custom Avalonia control

Usually an app should **generate** wrappers for its own controls with the component generator (a source generator
in the library package) instead: see
the portable skill [`docs/skills/create-avalonia-blazorbinding`](../../../docs/skills/create-avalonia-blazorbinding/SKILL.md).
Write a wrapper by hand when the generator can't express the control, or to explain how wrappers work. It's the same shape the generator emits, so **generated files in `src/BlazorBindings.AvaloniaBindings/Elements/`
are the best reference**. A complete annotated example is in [references/example-wrapper.md](references/example-wrapper.md).

Built-in Avalonia control instead? Use skill `add-avalonia-control`.

## Steps

1. **Base class first.** Find the Avalonia base class of the control (e.g. `ContentControl`, `TemplatedControl`,
   `Control`). Its Blazor wrapper must exist (`Elements/**/<Base>.generated.cs`). If not, wrap the base first.
2. **Create the class** with the **same name** as the Avalonia control, `partial`, inheriting from the *Blazor*
   wrapper of the base class. Alias native namespaces, e.g. `using AC = Avalonia.Controls;` and `using MyLib = Vendor.Controls;`.
3. **One `[Parameter]` property per Avalonia property**, same name, using the *value type* (nullable for value
   types: `Thickness?`, `bool?`), **not** `StyledProperty<T>`. Template/content properties use `RenderFragment`
   (or `RenderFragment<T>` for item templates).
4. **Events** → `[Parameter] public EventCallback<TArgs> OnXxx { get; set; }`.
5. `NativeControl` accessor + `CreateNativeElement()` returning a new native control.
6. **Override `HandleParameter(string name, object value)`**: one `case nameof(Prop):` per parameter. Only assign
   when the value changed. Fall back to the Avalonia default when `null`. Call `base.HandleParameter` in `default`.
   For events: unsubscribe, then subscribe a handler that calls `InvokeEventCallback(OnXxx, e)`.
7. **RenderFragment properties** → override `RenderAdditionalElementContent` and call the right
   `RenderTreeBuilderHelper` method (`AddContentProperty`, `AddDataTemplateProperty`, … look at `ContentControl` /
   `ItemsControl` generated files for which one fits).
8. **Attached properties** → register handlers in the static constructor via `RegisterAdditionalHandlers()`
   using `AttachedPropertyRegistry.RegisterAttachedPropertyHandler("Owner.Property", ...)` (pattern:
   `Canvas.generated.attachment.cs`, `Grid.generated.attachment.cs`).
   The analyzer `BBAR001` accepts such a name in `.razor` files of the same project (it reads literal
   registrations in source), but not in other projects (it can't see method bodies of referenced assemblies):
   prefer the generator (`GenerateComponent` on the owner type), which also creates an `Owner_Attachment` component.
9. Make the namespace available in the consuming app's `_Imports.razor`.

## Verify

- Render it in a test (`[AvaloniaTest]`, `Render<NativeType>(@<MyControl ... />)`) and assert native properties
  and events (skill `build-and-test`).
- Or put it on a page in a sample app and run it (skill `control-gallery-sample`).

## Pitfalls

- Name clash between Blazor and native type → always use the alias (`AC.Button`) for native types.
- Forgetting `!Equals(...)` guards causes re-entrancy or lost two-way bindings.
- Forgetting to unsubscribe before subscribing causes duplicate event invocations on re-render.
- Value-type parameters must be nullable so "not set" restores the Avalonia default.
- Keep wrappers trim/AOT-safe (the library is `IsAotCompatible`): no `dynamic`, and annotate any `Type` parameter
  that is used to create components with `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]`. A
  wrapper library of your own can set `<IsAotCompatible>true</IsAotCompatible>` to get the same analyzer checks.
