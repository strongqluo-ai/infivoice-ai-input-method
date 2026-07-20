# Bundled model files

Run `scripts/Prepare-Model.ps1` on Windows before publishing. It downloads the
official sherpa-onnx archive and creates this verified directory:

- `sensevoice-small-int8/model.int8.onnx`
- `sensevoice-small-int8/tokens.txt`
- `sensevoice-small-int8/MODEL_LICENSE`
- `sensevoice-small-int8/manifest.json`

The application refuses to initialize recognition when the manifest is absent or a SHA-256 check fails.
