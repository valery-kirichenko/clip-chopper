using System.Collections.Generic;
using ClipChopper.Domain;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp
{
    public sealed partial class AdvancedSaveOutputPage : Page
    {
        public AdvancedSaveOutputPage()
        {
            InitializeComponent();
        }

        internal void SetFileTypes(AdvancedSaveSettings settings, IReadOnlyList<string> extensions)
        {
            FileTypes.Items.Add("Same as source");
            FileTypes.SelectedIndex = 0;
            foreach (var extension in extensions)
            {
                FileTypes.Items.Add(extension[1..].ToUpperInvariant());
                if (extension == settings.OutputExtension)
                {
                    FileTypes.SelectedIndex = FileTypes.Items.Count - 1;
                }
            }

            FileTypes.SelectionChanged += (_, _) =>
            {
                var index = FileTypes.SelectedIndex;
                settings.OutputExtension = index > 0 ? extensions[index - 1] : null;
            };
        }
    }
}
