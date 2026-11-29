using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MiniAV.Engines.Hash;

namespace MiniAV.Wpf;

public partial class CustomSignatureWindow : Window
{
    private readonly string databasePath;

    public CustomSignatureWindow(string databasePath)
    {
        this.databasePath = databasePath;
        InitializeComponent();
        DatabasePathText.Text = databasePath;
        SetEditor(null);
        RunOperation(() =>
        {
            RefreshRules();
            return File.Exists(databasePath) ? "Database loaded." : "Add or import a rule to create this database.";
        });
    }

    private CustomSignatureRule? SelectedRule => RulesGrid.SelectedItem as CustomSignatureRule;

    private void RefreshRules(string? selectedId = null)
    {
        IReadOnlyList<CustomSignatureRule> rules;
        try { rules = CustomSignatureStore.List(databasePath); }
        catch (FileNotFoundException) { rules = []; }

        RulesGrid.ItemsSource = rules;
        RulesGrid.SelectedItem = rules.FirstOrDefault(rule =>
            StringComparer.OrdinalIgnoreCase.Equals(rule.Id, selectedId));
        SetEditor(SelectedRule);
    }

    private void SetEditor(CustomSignatureRule? rule)
    {
        RuleIdBox.Text = rule?.Id ?? "";
        RuleIdBox.IsReadOnly = rule is not null;
        RuleNameBox.Text = rule?.Name ?? "";
        RuleTypeBox.SelectedIndex = rule?.Pattern is not null ? 1 : 0;
        RuleTypeBox.IsEnabled = rule is null;
        DigestBox.Text = rule?.Value ?? "";
        OffsetBox.Text = rule?.Offset?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        UpdatePatternControls();
        DescriptionBox.Text = rule?.Description ?? "";
        SourceBox.Text = rule?.Source ?? "";
        SaveRuleButton.Content = rule is null ? "Add rule" : "Save changes";
        ToggleButton.Content = rule is { Enabled: false } ? "Enable" : "Disable";
        ToggleButton.IsEnabled = DeleteButton.IsEnabled = rule is not null;
    }

    private void Rules_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RuleIdBox is not null) SetEditor(SelectedRule);
    }

    private void RuleType_Changed(object sender, SelectionChangedEventArgs e) => UpdatePatternControls();

    private void UpdatePatternControls()
    {
        if (OffsetBox is null) return;
        var pattern = RuleTypeBox.SelectedIndex == 1;
        OffsetBox.IsEnabled = pattern;
        ValueLabel.Content = pattern ? "_Hex pattern" : "_SHA-256";
        DigestBox.ToolTip = pattern ? "Space-separated hex bytes, for example 4D ?? 41." : "64 hexadecimal characters.";
    }

    private void NewRule_Click(object sender, RoutedEventArgs e)
    {
        RulesGrid.SelectedItem = null;
        SetEditor(null);
        RuleIdBox.Focus();
    }

    private void SaveRule_Click(object sender, RoutedEventArgs e)
    {
        var selected = SelectedRule;
        var id = RuleIdBox.Text.Trim();
        var name = RuleNameBox.Text.Trim();
        var digest = DigestBox.Text.Trim();
        var description = DescriptionBox.Text.Trim();
        var source = SourceBox.Text.Trim();
        RunOperation(() =>
        {
            if (RuleTypeBox.SelectedIndex == 1)
            {
                var offsetText = OffsetBox.Text.Trim();
                var offset = CustomSignatureStore.ParsePatternOffset(offsetText.Length == 0 ? "any" : offsetText);
                if (selected is null)
                    CustomSignatureStore.AddPattern(databasePath, id, digest, offset, name,
                        description.Length == 0 ? null : description, source.Length == 0 ? null : source);
                else
                    CustomSignatureStore.UpdatePattern(databasePath, selected.Id, digest, offset, name, description, source);
            }
            else if (selected is null)
                CustomSignatureStore.Add(databasePath, id, digest, name,
                    description.Length == 0 ? null : description, source.Length == 0 ? null : source);
            else
                CustomSignatureStore.Update(databasePath, selected.Id, digest, name, description, source);
            RefreshRules(id);
            return selected is null ? "Rule added." : "Changes saved.";
        });
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRule is not { } rule) return;
        RunOperation(() =>
        {
            CustomSignatureStore.SetEnabled(databasePath, rule.Id, !rule.Enabled);
            RefreshRules(rule.Id);
            return rule.Enabled ? "Rule disabled." : "Rule enabled.";
        });
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRule is not { } rule ||
            MessageBox.Show(this, $"Remove rule '{rule.Id}' from this database?", "Delete signature rule",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        RunOperation(() =>
        {
            CustomSignatureStore.Remove(databasePath, rule.Id);
            RefreshRules();
            return "Rule deleted.";
        });
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Import custom signature rules", Filter = "JSON files (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        RunOperation(() =>
        {
            var count = CustomSignatureStore.Import(databasePath, dialog.FileName);
            RefreshRules();
            return $"Imported rules: {count}.";
        });
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export custom signature rules", Filter = "JSON files (*.json)|*.json",
            FileName = "MiniAV-signatures-backup.json", OverwritePrompt = false
        };
        if (dialog.ShowDialog(this) != true) return;
        RunOperation(() =>
        {
            var count = CustomSignatureStore.Export(databasePath, dialog.FileName);
            return $"Exported rules: {count}.";
        });
    }

    private void RunOperation(Func<string> operation)
    {
        try { RuleStatusText.Text = operation(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or JsonException or NotSupportedException or ArgumentException)
        {
            RuleStatusText.Text = ex.Message;
        }
    }
}
