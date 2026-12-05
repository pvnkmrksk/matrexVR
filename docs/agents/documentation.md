# Documentation agent

Read [repository instructions](../../AGENTS.md), [custom-experiments.md](custom-experiments.md), and the relevant C# implementation before editing any guide. Readers include experimentalists using a downloaded `0.5.0+` desktop player and developers extending the Unity source; state clearly which workflow each section addresses.

## Sources and ownership

- `README.md` is the publication front door: lead with the 9 experimental modalities, 5-minute hardware-free quick start, Optomotor psychophysical quantification & parameter sweeps, self-documenting exported `<run>/README.md` structure, MCP control, Real World Terrain authoring link, and AI-agent extension workflow.
- `docs/experimental-modalities.md`, `docs/optomotor.md`, `docs/satellite-terrain-rwt.md`, `docs/getting-started.md`, `docs/ai-control.md`, and topic guides hold Markdown source. `docs/manual/navigation.json` defines the published manual's chapters.
- `tools/build_docs_site.py` generates `docs/manual/generated/schema-*.md`, `docs/site/manual/`, browser-local search data, and copied reference assets using installed Pandoc.
- `docs/site/index.html` and `docs/site/assets/` form the landing page. GitHub Pages deploys the committed `docs/site` tree on pushes to `main`; editing Markdown alone does not update the published manual.
- Configuration schema source lives in `Assets/Editor/ConfigurationSchemaBuilder.cs`; its generated catalog is `Assets/Resources/ConfigurationUI/schemas.json`.

## Completion checklist

1. Verify every option name, unit, formula, file location, dependency version, and scene capability against the current C# source. Distinguish desktop-player recipes from source-build extensions (`Choice_Forrest`, RWT scene authoring).
2. Provide copyable commands and JSON snippets with explicit paths and observable success checkpoints.
3. Whenever manual Markdown, `navigation.json`, `schemas.json`, or `docs/site/index.html` changes, rebuild and verify:

   ```sh
   python3 tools/build_docs_site.py
   python3 tools/test_docs_site.py --require-gallery
   node tools/test_manual_search.cjs
   node tools/test_release_downloads.cjs
   python3 tools/validate_extension_contracts.py
   ```

4. Keep image credits/provenance and descriptive `alt` text intact. Check relative Markdown links in guides outside `navigation.json`, and never add unreferenced dated validation JSON dumps to `docs/`.
5. For configuration examples, run `python3 tools/validate_config_templates.py`.
