# 技术验证工具

准备 WAV 样本；可选 `refs.tsv` 每行格式为 `文件名<TAB>参考文本`。执行：

```powershell
dotnet run -c Release --project tools/VoiceInput.Benchmark -- `
  --model-dir src/VoiceInput.Windows/Models/sensevoice-small-int8 `
  --wav-dir samples --iterations 200 --references samples/refs.tsv `
  --output artifacts/sensevoice-report.json
```

将 `--provider` 改为 `paraformer` 并传入 Paraformer 模型目录，以相同样本生成第二份
报告。仅当 Paraformer 的 MeanCer 比 SenseVoice 低超过 0.02 时切换默认模型；若
15 秒样本预热后 P95 超过 2000 ms，再单独研究 CUDA Provider。
