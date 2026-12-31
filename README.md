# Chirp 英语与日语口语陪练

Windows x64 本地桌面应用。双击 outputs\Chirp\Chirp.exe，点左上角的“英语”或“日语”。切换语言会开始新一轮，已完成的对话可从“练习记录”继续。

## 日语模式

- 选择朋友聊天或外教训练。日语有独立的八组场景、四档难度和本机音色。
- 默认用日语识别。想用中文提问时，可以打字，或在设置中选择中日文自动检测、中文求助。
- “假名”显示本机生成的读音提示。跟读时会将汉字和假名转换成读音后再对照。识别、假名及语法反馈可能有误，尤其是人名和多音字。程序不做音高或口音评分。
- 练习记录仍使用 %LOCALAPPDATA%\ChirpPractice\journal.json。旧记录默认英语，识别语言、音色、语速、场景和难度按语种分别保存。

## 源码和运行环境

应用源码位于 work\src，使用本机 .NET Framework 编译器构建。运行 work\build.ps1 生成桌面程序，运行 work\test.ps1 验证两种语言的识别、对话、反馈和朗读生成。测试用合成语音，不采集真人录音。详见 work\构建说明.txt。

生成的 outputs 目录不纳入版本控制。构建依赖其中的 Whisper、Sherpa-ONNX 和 Kokoro 文件，运行依赖本机 Ollama 安装与模型缓存以及 Windows 的日语语音和语言支持。

## 恢复开发

这是 Windows x64 双语版的源码快照。可先阅读[使用说明](docs/使用说明.txt)和[组件来源及版本](docs/组件来源.txt)。在保留了本地运行环境的电脑上，也可以直接复用原来的 outputs\Chirp 目录。

1. 准备 .NET Framework 4.8、Windows 10 或 11 SDK、Windows 日语语音和语言组件。安装 Ollama 并准备 qwen3:8b 模型。当前程序使用 Ollama 自带的 lib\ollama\llama-server.exe。
2. 在 outputs\Chirp 下放入 sherpa-onnx 1.12.17 的 lib\net45\sherpa-onnx.dll，以及对应 Windows x64 包中 runtimes\win-x64\native 下的 onnxruntime.dll 和 sherpa-onnx-c-api.dll。
3. 将 Kokoro 英语包解压到 outputs\Chirp\kokoro-en-v0_19。将 whisper-cli.exe、配套 DLL 和多语言 ggml-base.bin 放到 outputs\Chirp\speech。
4. 关闭运行中的 Chirp。在仓库根目录用 PowerShell 运行 .\work\build.ps1 和 .\work\test.ps1。构建成功后双击 outputs\Chirp\Chirp.exe。

### 待改进的语音体验

当前录音按固定音量阈值判断是否有人声，默认连续两秒低于阈值就结束。用合成英语语音测试时，句中停顿较长会让后半句被截断，后半句特别轻时即使手动停止也可能漏识别。恢复开发时可优先测试真人收音、可调停顿时间和低音量识别。现有自动化测试使用合成语音，尚未覆盖真人麦克风表现。
