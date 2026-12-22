using System;
using System.IO;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.AdvancedSave;

internal sealed class OutputNameEditor(TextBox box, Button reset, TextBlock error)
{
    private FileInfo? _source;
    private bool _trim;
    private bool _edited;
    private bool _refreshing;

    public event EventHandler? ValidityChanged;
    public bool HasError { get; private set; }

    public void Bind(AdvancedSaveDraft draft, bool trim)
    {
        _trim = trim;
        box.TextChanging += (_, _) =>
        {
            if (_refreshing)
            {
                return;
            }

            _edited = true;
            reset.Visibility = Visibility.Visible;
            try
            {
                SetName(draft, box.Text);
                ShowError(null);
            }
            catch (ArgumentException invalid)
            {
                ShowError(invalid.Message);
            }
        };
        reset.Click += (_, _) => Reset(draft);
    }

    public void SetSource(AdvancedSaveDraft draft, FileInfo? source)
    {
        if (_source != null && string.Equals(_source.FullName, source?.FullName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _source = source;
        box.IsEnabled = source != null;
        Reset(draft);
    }

    public void SetActive(bool active)
    {
        box.IsEnabled = active && _source != null;
        reset.IsEnabled = active;
        error.Visibility = active && HasError ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Refresh(AdvancedSaveSettings settings)
    {
        if (_edited)
        {
            return;
        }

        _refreshing = true;
        try
        {
            box.Text = _source == null ? string.Empty : _trim
                ? settings.ResolveTrimName(_source).Stem
                : settings.ResolveShareName(_source).Stem;
            ShowError(null);
        }
        catch (ArgumentException invalid)
        {
            box.Text = string.Empty;
            ShowError(invalid.Message);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void Reset(AdvancedSaveDraft draft)
    {
        if (_edited)
        {
            _edited = false;
            reset.Visibility = Visibility.Collapsed;
            SetName(draft, null);
        }
        Refresh(draft.Settings);
    }

    private void SetName(AdvancedSaveDraft draft, string? stem)
    {
        if (_trim)
        {
            draft.SetTrimName(stem);
        }
        else
        {
            draft.SetShareName(stem);
        }
    }

    private void ShowError(string? message)
    {
        error.Text = message ?? string.Empty;
        error.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        if (HasError != (message != null))
        {
            HasError = message != null;
            ValidityChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
