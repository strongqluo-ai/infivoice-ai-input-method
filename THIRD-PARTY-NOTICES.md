# Third-Party Notices

Infivoice AI Input Method uses the following third-party components. The repository's MIT License does not replace their licenses.

- **SenseVoice Small INT8 model** (FunASR / FunAudioLLM): governed by the [FunASR Model Open Source License Agreement](https://github.com/modelscope/FunASR/blob/main/MODEL_LICENSE). The packaging process retains the model name, origin, and a `MODEL_LICENSE` copy fetched by the model preparation script.
- **sherpa-onnx**: Apache License 2.0.
- **NAudio**: MIT License.
- **ONNX Runtime and native dependencies distributed in the sherpa-onnx NuGet package**: governed by their respective licenses.

The default model archive is `sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17`, obtained from the official [sherpa-onnx model release](https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models).

Anyone distributing binaries or model weights should review the license files included with the exact dependency versions and model artifacts being distributed.
