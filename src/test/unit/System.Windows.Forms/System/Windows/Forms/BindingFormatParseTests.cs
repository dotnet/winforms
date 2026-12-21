// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms.DataBinding.TestUtilities;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests formatting, parsing and completion reporting of attached bindings without creating a window.
/// </summary>
public class BindingFormatParseTests
{
    [WinFormsTheory]
    [InlineData("en-US", "1,234.50", "9,876.25", "0.50")]
    [InlineData("de-DE", "1.234,50", "9.876,25", "0,50")]
    public void Binding_FormatStringAndFormatInfo_FormatAndParseWithBindingCulture(
        string cultureName,
        string expectedInitialText,
        string editedText,
        string expectedPushedText)
    {
        // A formatting-enabled binding formats source values with its format string and culture,
        // and parses edited text back with the same culture rather than the thread culture.
        using TextTarget target = new();
        Record source = new() { Amount = 1234.5m };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Amount))
        {
            FormattingEnabled = true,
            DataSourceUpdateMode = DataSourceUpdateMode.OnPropertyChanged,
            FormatString = "N2",
            FormatInfo = CultureInfo.GetCultureInfo(cultureName)
        };
        target.DataBindings.Add(binding);
        Assert.Equal(expectedInitialText, target.Text);
        List<BindingCompleteEventArgs> completions = [];
        binding.BindingComplete += (_, e) => completions.Add(e);

        target.Text = editedText;

        Assert.Equal(9876.25m, source.Amount);
        Assert.Equal(editedText, target.Text);
        BindingCompleteEventArgs completion = Assert.Single(completions);
        Assert.Equal(BindingCompleteContext.DataSourceUpdate, completion.BindingCompleteContext);
        Assert.Equal(BindingCompleteState.Success, completion.BindingCompleteState);

        source.Amount = 0.5m;

        Assert.Equal(expectedPushedText, target.Text);
    }

    [WinFormsTheory]
    [InlineData(true, "0005")]
    [InlineData(false, "5")]
    public void Binding_FormatString_AppliesOnlyWhenFormattingEnabled(bool formattingEnabled, string expectedText)
    {
        // The format string is honored only by formatting-enabled bindings; other bindings
        // fall back to a plain conversion of the source value.
        using TextTarget target = new();
        Record source = new() { Score = 5 };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Score))
        {
            FormattingEnabled = formattingEnabled,
            FormatString = "D4",
            FormatInfo = CultureInfo.InvariantCulture
        };

        target.DataBindings.Add(binding);

        Assert.True(binding.IsBinding);
        Assert.Equal(expectedText, target.Text);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Binding_FormatAndParseHandlers_ReplaceConvertedValues(bool formattingEnabled)
    {
        // Values supplied by Format and Parse handlers replace the default conversions in both
        // directions, and each handler is asked for the type expected on its side of the binding.
        using TextTarget target = new();
        Record source = new() { Score = 5 };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Score))
        {
            FormattingEnabled = formattingEnabled,
            DataSourceUpdateMode = DataSourceUpdateMode.OnPropertyChanged
        };
        List<Type> formatTypes = [];
        List<Type> parseTypes = [];
        binding.Format += (_, e) =>
        {
            formatTypes.Add(e.DesiredType!);
            e.Value = $"#{e.Value}";
        };
        binding.Parse += (_, e) =>
        {
            parseTypes.Add(e.DesiredType!);
            e.Value = int.Parse(((string)e.Value!).AsSpan(1), CultureInfo.InvariantCulture);
        };

        target.DataBindings.Add(binding);
        Assert.Equal("#5", target.Text);

        target.Text = "#42";
        Assert.Equal(42, source.Score);

        source.Score = 7;
        Assert.Equal("#7", target.Text);

        Assert.NotEmpty(formatTypes);
        Assert.All(formatTypes, type => Assert.Equal(typeof(string), type));
        Assert.NotEmpty(parseTypes);
        Assert.All(parseTypes, type => Assert.Equal(typeof(int), type));
    }

    public static IEnumerable<TheoryDataRow<string, string, bool, object?, object?>> NullRepresentation_TestData()
    {
        // Without an explicit data source null value, a reference-type member stores a null reference.
        yield return new(nameof(Record.Value), "x", false, null, null);

        // A sentinel data source null value is stored for, and recognized from, a reference-type member.
        yield return new(nameof(Record.Value), "x", true, "<null>", "<null>");

        // A nullable member stores an empty nullable value.
        yield return new(nameof(Record.Count), "3", false, null, null);

        // A sentinel data source null value is stored for, and recognized from, a value-type member.
        yield return new(nameof(Record.Score), "5", true, -1, -1);
    }

    [WinFormsTheory]
    [MemberData(nameof(NullRepresentation_TestData))]
    public void Binding_NullValue_ParsesToDataSourceNullAndFormatsBack(
        string dataMember,
        string expectedInitialText,
        bool setDataSourceNullValue,
        object? dataSourceNullValue,
        object? expectedSourceValue)
    {
        // Text matching the formatted null value, regardless of case, is stored as the data source
        // representation of null, and that stored null is formatted back as the null value.
        using TextTarget target = new();
        Record source = new() { Score = 5, Count = 3, Value = "x" };
        Binding binding = new(nameof(TextTarget.Text), source, dataMember)
        {
            FormattingEnabled = true,
            DataSourceUpdateMode = DataSourceUpdateMode.OnPropertyChanged,
            FormatInfo = CultureInfo.InvariantCulture,
            NullValue = "(none)"
        };
        if (setDataSourceNullValue)
        {
            binding.DataSourceNullValue = dataSourceNullValue;
        }

        target.DataBindings.Add(binding);
        Assert.Equal(expectedInitialText, target.Text);

        target.Text = "(NONE)";

        Assert.Equal(expectedSourceValue, typeof(Record).GetProperty(dataMember)!.GetValue(source));

        binding.ReadValue();

        Assert.Equal("(none)", target.Text);
    }

    [WinFormsTheory]
    [InlineData(null, "")]
    [InlineData("(none)", "(none)")]
    public void Binding_DBNullSourceValue_FormatsAsNullValueOrEmptyText(string? nullValue, string expectedText)
    {
        // A DBNull source value is displayed as the binding's null value, or as empty text when
        // no null value is configured for a text property.
        using TextTarget target = new() { Text = "old" };
        Record source = new() { Value = DBNull.Value };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Value))
        {
            FormattingEnabled = true,
            NullValue = nullValue
        };

        target.DataBindings.Add(binding);

        Assert.True(binding.IsBinding);
        Assert.Equal(expectedText, target.Text);
        Assert.Same(DBNull.Value, source.Value);
    }

    [WinFormsFact]
    public void Binding_ParseFailureWithFormattingEnabled_ReportsExceptionAndCancelsValidation()
    {
        // When formatting is enabled, text that cannot be parsed is reported as a canceled
        // exception completion, leaving both the source value and the user's text untouched.
        using TextTarget target = new();
        Record source = new() { Score = 5 };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Score))
        {
            FormattingEnabled = true,
            FormatInfo = CultureInfo.InvariantCulture
        };
        target.DataBindings.Add(binding);
        List<BindingCompleteEventArgs> completions = [];
        binding.BindingComplete += (_, e) => completions.Add(e);
        target.Text = "abc";

        CancelEventArgs validatingArgs = new();
        target.RaiseValidating(validatingArgs);

        Assert.True(validatingArgs.Cancel);
        Assert.Equal(5, source.Score);
        Assert.Equal("abc", target.Text);
        BindingCompleteEventArgs completion = Assert.Single(completions);
        Assert.Equal(BindingCompleteContext.DataSourceUpdate, completion.BindingCompleteContext);
        Assert.Equal(BindingCompleteState.Exception, completion.BindingCompleteState);
        Assert.True(completion.Cancel);
        FormatException exception = Assert.IsType<FormatException>(completion.Exception);
        Assert.Equal(exception.Message, completion.ErrorText);

        binding.ReadValue();

        Assert.Equal("5", target.Text);
        Assert.Equal(2, completions.Count);
        Assert.Equal(BindingCompleteContext.ControlUpdate, completions[1].BindingCompleteContext);
        Assert.Equal(BindingCompleteState.Success, completions[1].BindingCompleteState);
    }

    [WinFormsFact]
    public void Binding_ParseFailureWithFormattingDisabled_RestoresControlFromSource()
    {
        // Without formatting, an unparsable value is silently replaced by the current source
        // value; validation is not canceled and no completion is reported.
        using TextTarget target = new();
        Record source = new() { Score = 5 };
        Binding binding = target.DataBindings.Add(nameof(TextTarget.Text), source, nameof(Record.Score), formattingEnabled: false);
        int completionCount = 0;
        binding.BindingComplete += (_, _) => completionCount++;
        target.Text = "abc";

        CancelEventArgs validatingArgs = new();
        target.RaiseValidating(validatingArgs);

        Assert.False(validatingArgs.Cancel);
        Assert.Equal(5, source.Score);
        Assert.Equal("5", target.Text);
        Assert.Equal(0, completionCount);
    }

    [WinFormsFact]
    public void Binding_FormatHandlerThrowsWithFormattingEnabled_ReportsCanceledControlUpdate()
    {
        // When formatting is enabled, an exception from a Format handler is reported as a canceled
        // control update instead of escaping ReadValue, and the control keeps its previous value.
        using TextTarget target = new();
        Record source = new() { Score = 5 };
        Binding binding = target.DataBindings.Add(nameof(TextTarget.Text), source, nameof(Record.Score), formattingEnabled: true);
        InvalidOperationException formatException = new("Format failed.");
        binding.Format += (_, _) => throw formatException;
        List<BindingCompleteEventArgs> completions = [];
        binding.BindingComplete += (_, e) => completions.Add(e);
        target.Text = "draft";

        binding.ReadValue();

        Assert.Equal("draft", target.Text);
        BindingCompleteEventArgs completion = Assert.Single(completions);
        Assert.Equal(BindingCompleteContext.ControlUpdate, completion.BindingCompleteContext);
        Assert.Equal(BindingCompleteState.Exception, completion.BindingCompleteState);
        Assert.True(completion.Cancel);
        Assert.Same(formatException, completion.Exception);
        Assert.Equal(formatException.Message, completion.ErrorText);
    }

    [WinFormsFact]
    public void Binding_FormatHandlerThrowsWithFormattingDisabled_PropagatesFromReadValue()
    {
        // Without formatting, an exception from a Format handler escapes ReadValue and the
        // control keeps its previous value.
        using TextTarget target = new();
        Record source = new() { Score = 5 };
        Binding binding = target.DataBindings.Add(nameof(TextTarget.Text), source, nameof(Record.Score), formattingEnabled: false);
        InvalidOperationException formatException = new("Format failed.");
        binding.Format += (_, _) => throw formatException;
        target.Text = "draft";

        Assert.Same(formatException, Assert.Throws<InvalidOperationException>(binding.ReadValue));
        Assert.Equal("draft", target.Text);
    }

    [WinFormsFact]
    public void Binding_WriteValueParseFailure_ReportsCanceledExceptionAndStaysDirty()
    {
        // A forced write of text that cannot be parsed is reported as a canceled exception
        // completion rather than a success, so both values are kept and the next validation
        // retries the conversion even though the text was not edited again.
        using TextTarget target = new();
        Record source = new() { Score = 5 };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Score))
        {
            FormattingEnabled = true,
            FormatInfo = CultureInfo.InvariantCulture
        };
        target.DataBindings.Add(binding);
        List<BindingCompleteEventArgs> completions = [];
        binding.BindingComplete += (_, e) => completions.Add(e);
        target.Text = "abc";

        binding.WriteValue();

        Assert.Equal(5, source.Score);
        Assert.Equal("abc", target.Text);
        BindingCompleteEventArgs completion = Assert.Single(completions);
        Assert.Equal(BindingCompleteContext.DataSourceUpdate, completion.BindingCompleteContext);
        Assert.Equal(BindingCompleteState.Exception, completion.BindingCompleteState);
        Assert.True(completion.Cancel);
        Assert.IsType<FormatException>(completion.Exception);

        CancelEventArgs validatingArgs = new();
        target.RaiseValidating(validatingArgs);

        Assert.True(validatingArgs.Cancel);
        Assert.Equal(5, source.Score);
        Assert.Equal(2, completions.Count);
        Assert.Equal(BindingCompleteState.Exception, completions[1].BindingCompleteState);
    }

    [WinFormsFact]
    public void Binding_DataSourceNullValueChangedWhileBound_MigratesStoredNullValue()
    {
        // Changing the data source null value of an active binding replaces a source value that
        // matched the previous null representation with the new one, keeping the control null.
        using TextTarget target = new();
        Record source = new() { Score = -1 };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Score))
        {
            FormattingEnabled = true,
            FormatInfo = CultureInfo.InvariantCulture,
            NullValue = "(none)",
            DataSourceNullValue = -1
        };
        target.DataBindings.Add(binding);
        Assert.Equal("(none)", target.Text);

        binding.DataSourceNullValue = 0;

        Assert.Equal(0, source.Score);
        Assert.Equal("(none)", target.Text);
    }

    [WinFormsFact]
    public void Binding_DataSourceNullValueChangedWhileBound_RefreshesControlForNewNullValue()
    {
        // Changing the data source null value of an active binding to the current source value
        // makes that value null, so the control is refreshed to display the null value.
        using TextTarget target = new();
        Record source = new() { Score = 0 };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Score))
        {
            FormattingEnabled = true,
            FormatInfo = CultureInfo.InvariantCulture,
            NullValue = "(none)"
        };
        target.DataBindings.Add(binding);
        Assert.Equal("0", target.Text);

        binding.DataSourceNullValue = 0;

        Assert.Equal(0, source.Score);
        Assert.Equal("(none)", target.Text);
    }

    [WinFormsFact]
    public void Binding_CanceledDataSourceUpdate_KeepsBindingDirtyUntilAccepted()
    {
        // Canceling a completed source update rejects the validation but does not mark the
        // control value as accepted, so the next validation pulls it again. Once accepted,
        // further validations are skipped until WriteValue forces another transfer.
        using TextTarget target = new();
        Record source = new() { Score = 5 };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Score))
        {
            FormattingEnabled = true,
            FormatInfo = CultureInfo.InvariantCulture
        };
        target.DataBindings.Add(binding);
        bool cancelUpdate = true;
        List<BindingCompleteState> updates = [];
        binding.BindingComplete += (_, e) =>
        {
            if (e.BindingCompleteContext == BindingCompleteContext.DataSourceUpdate)
            {
                updates.Add(e.BindingCompleteState);
                e.Cancel = cancelUpdate;
            }
        };
        target.Text = "12";

        CancelEventArgs canceledValidation = new();
        target.RaiseValidating(canceledValidation);

        Assert.True(canceledValidation.Cancel);
        Assert.Equal(12, source.Score);
        Assert.Equal([BindingCompleteState.Success], updates);

        cancelUpdate = false;
        CancelEventArgs acceptedValidation = new();
        target.RaiseValidating(acceptedValidation);

        Assert.False(acceptedValidation.Cancel);
        Assert.Equal(2, updates.Count);

        CancelEventArgs cleanValidation = new();
        target.RaiseValidating(cleanValidation);

        Assert.False(cleanValidation.Cancel);
        Assert.Equal(2, updates.Count);

        binding.WriteValue();

        Assert.Equal(3, updates.Count);
        Assert.Equal(12, source.Score);
    }

    [WinFormsFact]
    public void Binding_SourceDataError_ReportsDataErrorWithoutCancelingAndStaysDirty()
    {
        // A data error reported by the source after an update is surfaced as a non-canceling
        // completion, but the value is not treated as accepted, so it is pulled again on the next
        // validation. Reading the value back reports the same data error.
        using TextTarget target = new();
        ValidatedRecord source = new() { Score = 5 };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Score))
        {
            FormattingEnabled = true,
            FormatInfo = CultureInfo.InvariantCulture
        };
        target.DataBindings.Add(binding);
        List<BindingCompleteEventArgs> completions = [];
        binding.BindingComplete += (_, e) => completions.Add(e);
        target.Text = "150";

        CancelEventArgs firstValidation = new();
        target.RaiseValidating(firstValidation);

        Assert.False(firstValidation.Cancel);
        Assert.Equal(150, source.Score);
        BindingCompleteEventArgs completion = Assert.Single(completions);
        Assert.Equal(BindingCompleteContext.DataSourceUpdate, completion.BindingCompleteContext);
        Assert.Equal(BindingCompleteState.DataError, completion.BindingCompleteState);
        Assert.Equal(ValidatedRecord.ScoreError, completion.ErrorText);
        Assert.Null(completion.Exception);
        Assert.False(completion.Cancel);

        CancelEventArgs secondValidation = new();
        target.RaiseValidating(secondValidation);

        Assert.False(secondValidation.Cancel);
        Assert.Equal(2, completions.Count);
        Assert.Equal(BindingCompleteState.DataError, completions[1].BindingCompleteState);

        binding.ReadValue();

        Assert.Equal("150", target.Text);
        Assert.Equal(3, completions.Count);
        Assert.Equal(BindingCompleteContext.ControlUpdate, completions[2].BindingCompleteContext);
        Assert.Equal(BindingCompleteState.DataError, completions[2].BindingCompleteState);
        Assert.Equal(ValidatedRecord.ScoreError, completions[2].ErrorText);
    }

    [WinFormsFact]
    public void Binding_ReadValueAndWriteValue_ForceFormattedTransfersWhenUpdatesAreDisabled()
    {
        // ReadValue and WriteValue transfer formatted and parsed values even when the binding
        // is configured never to update the control or the source on its own.
        using TextTarget target = new();
        Record source = new() { Amount = 2.5m };
        Binding binding = new(nameof(TextTarget.Text), source, nameof(Record.Amount))
        {
            FormattingEnabled = true,
            DataSourceUpdateMode = DataSourceUpdateMode.Never,
            FormatString = "N1",
            FormatInfo = CultureInfo.InvariantCulture
        };
        target.DataBindings.Add(binding);
        binding.ControlUpdateMode = ControlUpdateMode.Never;
        Assert.Equal("2.5", target.Text);
        List<BindingCompleteEventArgs> completions = [];
        binding.BindingComplete += (_, e) => completions.Add(e);

        source.Amount = 1234.5m;
        Assert.Equal("2.5", target.Text);

        binding.ReadValue();

        Assert.Equal("1,234.5", target.Text);

        target.Text = "7.5";
        CancelEventArgs validatingArgs = new();
        target.RaiseValidating(validatingArgs);

        Assert.False(validatingArgs.Cancel);
        Assert.Equal(1234.5m, source.Amount);

        binding.WriteValue();

        Assert.Equal(7.5m, source.Amount);
        Assert.Equal(
            [BindingCompleteContext.ControlUpdate, BindingCompleteContext.DataSourceUpdate],
            completions.Select(e => e.BindingCompleteContext));
        Assert.All(completions, e => Assert.Equal(BindingCompleteState.Success, e.BindingCompleteState));
    }

    /// <summary>
    ///  A windowless binding target with a change-notifying text value and a validation event.
    /// </summary>
    private sealed class TextTarget : Component, IBindableComponent
    {
        private string? _text = string.Empty;

        public TextTarget() => DataBindings = new ControlBindingsCollection(this);

        public event EventHandler? TextChanged;

        public event CancelEventHandler? Validating;

        public ControlBindingsCollection DataBindings { get; }

        public BindingContext BindingContext { get; set; } = [];

        BindingContext? IBindableComponent.BindingContext
        {
            get => BindingContext;
            set => BindingContext = value ?? throw new ArgumentNullException(nameof(value));
        }

        public string? Text
        {
            get => _text;
            set
            {
                if (_text != value)
                {
                    _text = value;
                    TextChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public void RaiseValidating(CancelEventArgs e) => Validating?.Invoke(this, e);

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DataBindings.Clear();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///  A data source with members of several types that notifies bindings of changes.
    /// </summary>
    private class Record : ViewModelBase
    {
        private decimal _amount;
        private int _score;
        private int? _count;
        private object? _value;

        public decimal Amount
        {
            get => _amount;
            set => SetProperty(ref _amount, value);
        }

        public int Score
        {
            get => _score;
            set => SetProperty(ref _score, value);
        }

        public int? Count
        {
            get => _count;
            set => SetProperty(ref _count, value);
        }

        public object? Value
        {
            get => _value;
            set => SetProperty(ref _value, value);
        }
    }

    /// <summary>
    ///  A data source that reports a data error when its score is out of range.
    /// </summary>
    private sealed class ValidatedRecord : Record, IDataErrorInfo
    {
        public const string ScoreError = "Score must not exceed 100.";

        public string Error => string.Empty;

        public string this[string columnName] => columnName == nameof(Score) && Score > 100 ? ScoreError : string.Empty;
    }
}
