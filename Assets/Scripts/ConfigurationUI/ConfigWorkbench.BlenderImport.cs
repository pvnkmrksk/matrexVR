using System;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private void ShowBlenderImport(Action<string> accept)
        {
            RequireApplied();
            var document = selected;
            var dialog = OpenModal("Import Blender model", "Blender must be installed. The converted model is saved in Config/Models/Imported; the source file stays unchanged.");
            var owner = modal;
            var fields = new VisualElement(); dialog.Add(fields);
            TextField PathField(string label, string initial, string extension)
            {
                var row = Row(); fields.Add(row);
                var input = new TextField(label) { value = initial }; input.style.flexGrow = 1; row.Add(input);
                row.Add(StudioButton("Browse…", "file", () => BrowseFile(label, extension, path => input.value = path), "quiet"));
                return input;
            }
            var source = PathField("Blender model", "", "blend"); source.name = "blender-source";
            var executable = PathField("Blender executable", BlenderModelImporter.FindBlender(), null); executable.name = "blender-executable";
            var texture = PathField("Base-color image (optional)", "", null); texture.name = "blender-texture";
            var hint = new Label("Optional image replaces base color on all model materials. Leave blank to keep Blender materials. Check the preview after import; procedural shaders may need baking in Blender.");
            hint.style.whiteSpace = WhiteSpace.Normal; fields.Add(hint);
            var status = new Label(); status.style.whiteSpace = WhiteSpace.Normal; dialog.Add(status);
            CancellationTokenSource pending = null;
            dialog.RegisterCallback<DetachFromPanelEvent>(_ => pending?.Cancel());
            var convert = StudioButton("Import model", "file", async () =>
            {
                if (pending != null) return;
                pending = new CancellationTokenSource(); var token = pending.Token;
                fields.SetEnabled(false);
                status.text = "Converting in Blender… Close this dialog to cancel.";
                try
                {
                    var resource = Resources.Load<TextAsset>("ModelImport/BlenderExport");
                    if (resource == null) throw new IOException("The Blender exporter is missing from this installation.");
                    string path = await BlenderModelImporter.ConvertAsync(executable.value, source.value, texture.value,
                        RuntimePaths.ConfigRoot, resource.text, token);
                    if (token.IsCancellationRequested || this == null || !isActiveAndEnabled || modal != owner || selected != document)
                    {
                        File.Delete(path);
                        return;
                    }
                    RequireApplied();
                    accept(Path.GetRelativePath(RuntimePaths.ConfigRoot, path).Replace('\\', '/'));
                    if (modal == owner) CloseModal();
                    UpdateStatus("Blender model imported. Review its preview and save changes.");
                }
                catch (OperationCanceledException) { }
                catch (Exception error)
                {
                    if (this != null && isActiveAndEnabled && modal == owner) status.text = error.GetBaseException().Message;
                }
                finally
                {
                    pending.Dispose(); pending = null;
                    if (modal == owner) fields.SetEnabled(true);
                }
            }, "primary");
            convert.name = "import-blender-model"; fields.Add(convert);
        }
    }
}
