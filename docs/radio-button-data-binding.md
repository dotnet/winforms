# Binding a group of RadioButton controls

Radio buttons with `AutoCheck = true` and the same parent (for example, a
`GroupBox`) are mutually exclusive. Bind each button's `Checked` property to a
separate Boolean property, and use `DataSourceUpdateMode.OnPropertyChanged` when
the data source should track the selection immediately:

```csharp
firstRadioButton.DataBindings.Add(
    nameof(RadioButton.Checked),
    selection,
    nameof(selection.FirstSelected),
    formattingEnabled: true,
    updateMode: DataSourceUpdateMode.OnPropertyChanged);

secondRadioButton.DataBindings.Add(
    nameof(RadioButton.Checked),
    selection,
    nameof(selection.SecondSelected),
    formattingEnabled: true,
    updateMode: DataSourceUpdateMode.OnPropertyChanged);
```

`selection` can be a data object or a `BindingSource`. Initialize its Boolean
properties with at most one selected value. Implement `INotifyPropertyChanged`
if subsequent changes to the object should update the controls.

When selection changes, the new button's `Checked` value is set before the
previously selected button is unchecked. The previous button's `CheckedChanged`
event is raised before the new button's event. This lets bindings write the
previous selection as `false` before writing the new selection as `true`, even
when source change notifications refresh the bindings synchronously.

For `OnPropertyChanged` bindings, automatic refreshes of the new button's
`Checked` value from the same current record are suppressed while it unchecks
its siblings, so a stale source value cannot undo the pending selection.
Changing currency, replacing the current record, or switching data sources
still refreshes the control; a pending selection must not be written to a
different record. Bindings using `OnValidation` or `Never`, other bound
properties, and explicit `Binding.ReadValue()` calls retain their normal refresh
behavior. This does not make the entire group an atomic transaction: event
handlers and source notifications can still observe intermediate source values.

Current-record checks participate in the binding's existing protected push
operation. With `FormattingEnabled = true`, source-read failures are reported
through `BindingComplete`, and recursive reads remain guarded. Setting
`ControlUpdateMode.Never` releases the saved current-record context; explicit
`ReadValue()` calls do not re-enable that tracking.

## The default update mode waits for validation

The `DataBindings.Add` overload without an update mode uses
`DataSourceUpdateMode.OnValidation`, not `OnPropertyChanged`. Changing a radio
button's `Checked` value does not itself validate the button. In particular,
automatically unchecking a sibling does not validate that sibling. The source
can consequently retain the old selected value, as in
[issue #5072](https://github.com/dotnet/winforms/issues/5072).

Use `OnPropertyChanged` for immediate selection tracking. `OnValidation` does not
provide an atomic commit for a group: writing one button's value can refresh
siblings before their pending values have been written. Do not assume that
changing selection or validating the newly selected button commits every
sibling's value. Applications requiring delayed commits can use a separate
editable selection object with `OnPropertyChanged` bindings, then validate and
copy that selection to the underlying model at the commit point.

`Binding.WriteValue()` is also available for explicitly writing an individual
binding, but bypasses its normal update timing and does not make grouped writes
atomic.
