# WeWallpaper

**非官方工具。不是 Anthropic 或 Wallpaper Engine 製作，也沒有得到他們的背書。**

在 Windows 11 上，讓動態桌布在 Claude Desktop 視窗後面播放。[English](README.md)

WeWallpaper 會把 Wallpaper Engine 的桌布（scene、影片或網頁）或你自己的圖片放在 Claude 視窗正後方，並讓 Claude 視窗變成半透明。Chat、Claude Duet 和 Code 分頁都能用。它不會改動 Claude 或 Wallpaper Engine 的任何檔案或程式碼。

![桌布庫和幾張圖片](docs/library.zh-TW.png)

![設定](docs/settings.zh-TW.png)

## 需要什麼

- 64 位元的 Windows 11 電腦和 Claude Desktop
- 動態桌布需要 [Wallpaper Engine](https://www.wallpaperengine.io)。沒有的話，也可以用自己的 jpg 和 png 圖片。

## 安裝

1. 從 [Releases](https://github.com/GiaoShou66/we-wallpaper/releases/latest) 下載 `WeWallpaper-Setup-<版本>.exe`。
2. 執行它。不需要系統管理員權限，會裝到 `%LOCALAPPDATA%\Programs\WeWallpaper`。
3. 照著開啟的視窗完成三個步驟。

### Windows 可能會警告你

安裝程式還沒有程式碼簽章，所以 Windows 不認識它，可能會顯示「Windows 已保護您的電腦」。繼續之前，請先確認這個檔案是 GitHub 用這裡的原始碼建置的。使用 [GitHub CLI](https://cli.github.com)：

```powershell
gh attestation verify .\WeWallpaper-Setup-<版本>.exe --repo GiaoShou66/we-wallpaper
```

檢查通過後，按「其他資訊」和「仍要執行」就會開始安裝。檢查失敗就刪掉檔案。

智慧型應用程式控制可能會完全擋下這個 app。這時請等有簽章的版本，並讓智慧型應用程式控制和 Defender 保持開啟。

### Code 分頁的 plugin

沒有 plugin，app 也能用。plugin 會在 Claude Code 加上 `/wallpaper` 指令。在終端機執行：

```powershell
claude plugin install we-wallpaper --marketplace GiaoShou66/we-wallpaper
```

Claude Code 可能會警告有 hook 可以核准或改寫工具呼叫。只要 plugin 帶有它無法檢查的 hooks module，它就會這樣說。這個 plugin 不碰工具呼叫，只處理 session 開始、它自己的指令和它自己的面板。

然後在 Code 分頁開一個新的 session，輸入 `/wallpaper`。

### Chat 的 extension

裝了之後，在 Chat 也能用 `/wallpaper`，或直接說「換下一張桌布」。

1. 從 [Releases](https://github.com/GiaoShou66/we-wallpaper/releases/latest) 下載 `WeWallpaper-<版本>.mcpb`。
2. 在 Claude Desktop 打開 Settings > Desktop app，按 Extensions 旁邊的 Manage。如果設定選單裡就有 Extensions，直接選它。
3. 把檔案拖進那一頁，按 Install。

然後在對話裡送出 `/wallpaper next`。指令清單裡不會出現 `/wallpaper`，但是 Claude 看得懂。

### Claude Duet

Duet 在雲端執行，自己用不到 extension，但可以把你的訊息傳給 Code 分頁的對話，由那個對話來用。

1. 裝好 extension。
2. 在 Claude 打開 Settings > Code，把「Connect new sessions to Remote Control」打開。
3. 在 Code 分頁開一個新對話，取名「Wallpaper」，輸入「換下一張桌布」。如果 Claude 問能不能用工具，就允許。
4. 跟 Duet 說一次：「以後我打 /wallpaper 開頭的訊息，就原樣傳給 Claude Code 的「Wallpaper」對話。」

然後在 Duet 送出 `/wallpaper next`。它傳訊息前可能會先問你。如果它連不到那個對話，就在 Code 分頁打開那個對話，再試一次。

## 使用

- **桌布庫：** 點一張桌布，再按「套用」。「加入圖片…」可以加入自己的圖片。
- **設定：** 不透明度 40 到 100%、聲音、跟隨桌面、易讀主題、幾個 Claude 視窗有桌布、快速鍵、開機時自動啟動。
- **狀態：** 哪些程式在執行、上次的錯誤。畫面不對勁時，按這裡的「重設 Claude 視窗」。
- **Ctrl+Alt+B** 開關桌布。
- 關掉視窗後，app 還在系統匣。在系統匣選單選「結束」才會停止，並讓 Claude 回到 100%。
- plugin 的指令寫在[它的 README](plugin/README.md)（英文）。extension 可以只打 `/wallpaper`，也可以加上 `on`、`off`、`next`、`set <名稱>` 或 `opacity <40-100>`。

如果 Claude 最大化時桌布不動了：在 Wallpaper Engine 開啟「設定 > 效能」，把「其他應用程式視窗最大化顯示時」改成「保持執行」。

## 更新

- **app：** 下載新的安裝程式並執行。它會關掉執行中的 app、換成新版再重新啟動，你的設定會保留。app 不會連上網路，「檢查更新」只會用瀏覽器開啟 Releases 頁面。
- **extension：** 下載新的檔案，拖進 Claude 的 Extensions 頁面，按 Update。
- **plugin：**

```powershell
claude plugin marketplace update giaoshou66
claude plugin update we-wallpaper@giaoshou66
```

## 解除安裝

- **app：** Windows 設定 > 應用程式 > 已安裝的應用程式 > WeWallpaper > 解除安裝。它會讓 Claude 回到 100%、停止 app 並移除開機啟動項目，也會問你要不要一起刪除設定。
- **extension：** 在 Claude 的 Extensions 頁面打開 WeWallpaper 的選單（…），選 Uninstall。
- **plugin：**

```powershell
claude plugin uninstall we-wallpaper@giaoshou66
claude plugin marketplace remove giaoshou66
```

如果 app 被強制關閉後 Claude 還是半透明，再啟動一次 app 就好，它啟動時會修復視窗。

## 限制

- Windows 會讓整個 Claude 視窗變淡，所以文字也會變淡。調高不透明度會比較清楚，在 Code 分頁還可以用易讀主題。Chat 和 Claude Duet 只有 Claude 自己的顏色：在 Claude 打開 Settings > General，把 Theme 選 Dark，Contrast 選 Increased。
- Wallpaper Engine 要在執行中，才能顯示它的桌布。不支援「應用程式」類型的桌布。
- 聲音關閉時，網頁桌布會在 Windows 的音量混音器裡被靜音。這時桌面上新開的網頁桌布也會一起靜音，直到 Claude 後面那張關閉。
- plugin 只在 Code 分頁有效，WSL 和 SSH session 不能用。extension 在 Chat 和 Code 分頁有效，Claude Duet 只能透過 Code 分頁的對話用到它。app 本身在哪裡都能用，包括快速鍵和系統匣圖示。
- 目前只在 Windows 11 和單一螢幕上測試過。

## 它會動到什麼

- **Claude：** 只改視窗的不透明度，還有最大化、還原、最小化時的動畫。顯示桌布時會關掉動畫，桌布才跟得上。兩個都是一般的 Windows 功能，關閉桌布後都會恢復。不注入程式碼、不改檔案、不開除錯連接埠。
- **檔案：** 設定、狀態、紀錄和小預覽圖，都在 `%USERPROFILE%\.we-wallpaper`。
- **網路：** 完全不連線，也沒有遙測。
- **Claude 看得到什麼：** Claude 使用 extension 時，桌布的名稱會成為對話的一部分，檔案路徑不會。

**為什麼 plugin 要用 WMI：** Claude Code 啟動的程式會在 Claude Desktop 的套件裡面執行，看到的是另一份 AppData 和登錄檔，Claude 更新時也可能把它們關掉。所以 plugin 透過 WMI（`Win32_Process.Create`）請 Windows 在套件外面啟動 app。惡意程式也會用 WMI，因此資安軟體可能會問你。plugin 只會啟動檔名是 `WeWallpaper.exe` 的檔案，而且只在你使用 `/wallpaper`、app 又沒有執行的時候。

## 自己建置

請看[英文說明](README.md#build-it-yourself)。

## 致謝

這些專案示範了怎麼把桌布放在 Claude 後面。它們都使用 MIT 授權，授權聲明可以在 app 的「關於 > 授權」看到：

- [ClaudeWEBg](https://github.com/GenjiM1n4moto/ClaudeWEBg)，(c) 2026 NQK923 和 ClaudeWEBg contributors
- [live-backdrop](https://github.com/marcossimo/live-backdrop)，(c) 2026 marcossimo 和 Live Backdrop contributors
- [Claude-Wallpaper](https://github.com/Youzi0821/Claude-Wallpaper)，(c) 2026 Youzi0821

## 授權

[MIT](LICENSE)
