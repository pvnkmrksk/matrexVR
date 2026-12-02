using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private void ShowSaveModel(string reference, Action<string> accept)
        {
            RequireApplied();
            if (string.IsNullOrWhiteSpace(reference)) throw new InvalidOperationException("Choose or import a custom model first.");
            var dialog = OpenModal("Save custom model", "Keep a named copy of this model and its embedded textures in your library for use in any experiment.");
            string suggested = Regex.Replace(Path.GetFileNameWithoutExtension(reference), "-[0-9a-fA-F]{32}$", "");
            var name = new TextField("Model name") { value = suggested, name = "saved-model-name" }; dialog.Add(name);
            dialog.Add(new Label("Saved models appear as ‘Saved · name’ in the Custom GLB list. Experiment appearance settings stay with each experiment."));
            var message = new Label(); message.style.whiteSpace = WhiteSpace.Normal; dialog.Add(message);
            dialog.Add(StudioButton("Save to library", "save", () => {
                try
                {
                    RequireApplied();
                    string source = ExperimentConfigFiles.Resolve(reference);
                    string saved = CustomModelLibrary.Save(RuntimePaths.ConfigRoot, source, name.value);
                    accept(saved); CloseModal(); UpdateStatus("Custom model saved to your library.");
                }
                catch (Exception error) { message.text = error.GetBaseException().Message; }
            }, "primary"));
            dialog.Q<Button>(className:"primary").name = "confirm-save-model";
        }
    }
}
