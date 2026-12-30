# 构建与素材

## 编译

在 64 位 Windows 中双击 `build.cmd` 或使用 PowerShell 运行 `.\build.ps1`。构建只调用系统 .NET Framework 编译器和本地文件操作，不下载依赖、不写入启动项，也不会启动桌宠。输出在 `release` 目录。

- `DoulongTX.exe` 运行桌宠。
- `RestoreTX.exe` 恢复原角色并关闭当前用户的换装自启。
- `laugh-source.wav`、`NOTICE.md` 和 `LICENCE.txt` 是可分离的笑声及其来源与许可。请将这三份文件放在一起。构建时会保留输出目录中已有的不同录音。

## 可选素材

### 录音

程序启动时从可执行文件所在目录依次查找 `laugh-source.wav` 和 `原版笑声.wav`，使用第一个可读取的候选文件。保留一个文件即可。如需切换，请完全退出程序后替换录音，再重新启动。

为配合 353 帧、每帧 40 毫秒的动作，录音需为 RIFF/WAV、单声道、22,050 Hz、16 位有符号 PCM，时长与 14.12 秒相差小于 10 毫秒。可以在提交前用下面的命令检查文件格式。测试读取音频并模拟播放，不调用扬声器。

```powershell
.\check-motion.ps1 -AudioFile .\assets\laugh-source.wav
```

如使用自备录音，请自行确认相应权限和署名要求。请勿将个人录音覆盖到仓库跟踪的原始素材中。

### 豆龙图集

默认构建仅提供奶蛙。如已持有具备相应使用权限的兼容图集，可以在本地创建 `local` 文件夹，将文件命名为 `atlas.png`，再运行以下命令。

```powershell
.\build.ps1 -IncludeDragon
```

图集布局参考 [Tequed232 / Douloong V2](https://github.com/tequed232/Douloong)，8 列、11 行，每格 192 × 208，总尺寸 1536 × 2288。编译时会把选配的图集嵌入程序，读取成功后启用「切换角色」。本仓库不含图集。请查看原作者关于角色与标志的说明，分享自己构建的程序前需另行核对素材使用范围。

## 代码导航

| 文件 | 用途 |
| --- | --- |
| `src/Doulong.cs` | 应用入口、透明窗口、托盘和菜单 |
| `src/Native.cs`、`src/DesktopState.cs` | 核对原窗口、临时隐藏和恢复、检测全屏与空闲 |
| `src/Motion.cs`、`src/Interaction.cs` | 追视、动作优先级、拖动、连点和待机 |
| `src/Naiwa*.cs` | 关节、姿势、捧腹大笑与逐帧绘制 |
| `src/LaughAudio.cs` | 读取和校验本地 PCM、控制播放与音量 |
| `src/FrameCache.cs`、`src/HeadTurn.cs` | 帧缓存、可选图集与转头过渡 |
| `src/Playback.cs`、`src/MenuPlacement.cs` | 偏好设置及多显示器菜单布局 |
| `src/Startup.cs` | 登录启动、单实例信号与恢复入口 |
| `tests` | 可独立编译的回归测试 |

运行 `.\check-motion.ps1` 时，脚本会编译并运行每个 `*Regression.cs` 文件。测试产物保存在 `release/tests`，该目录不会随源代码提交。
