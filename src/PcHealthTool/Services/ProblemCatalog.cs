using PcHealthTool.Models;

namespace PcHealthTool.Services;

/// <summary>Where a search result takes the user.</summary>
public abstract record ProblemTarget
{
    private ProblemTarget() { }

    public sealed record Page(AppPage AppPage) : ProblemTarget;

    /// <summary>A Windows page or tool. A <paramref name="Warning"/> is shown first and the user must agree to it.</summary>
    public sealed record Windows(string Name, string Command, string? Warning = null) : ProblemTarget;

    /// <summary>Nothing to open: <see cref="Problem.Shortcut"/> is the answer.</summary>
    public sealed record ShortcutOnly : ProblemTarget;
}

/// <summary>
/// Something people want to fix or find. Text is English; the UI translates it with <see cref="L.T"/>.
/// Keywords are search data in English and Chinese, separated by spaces, and are never shown.
/// </summary>
/// <param name="Id">Stable name, used by tests.</param>
/// <param name="Topic">The Home tile it is listed under.</param>
/// <param name="Strong">Words that name this problem.</param>
/// <param name="Weak">Related words that also fit other problems.</param>
/// <param name="Shortcut">How to get there without this app.</param>
public sealed record Problem(string Id, Topic Topic, string Icon, string Title, string Detail, ProblemTarget Target, string Strong, string Weak, string? Shortcut = null);

/// <summary>Groups problems for browsing, for people who do not know what to type.</summary>
public enum Topic { Internet, SlowPc, Sound, Storage, Devices, Screen, Apps, CrashesAndSecurity, Personal, Shortcuts, WindowsTools }

/// <summary>A topic as shown on Home. Text is English; the UI translates it with <see cref="L.T"/>.</summary>
public sealed record TopicInfo(Topic Topic, string Icon, string Title, string Detail);

public static class ProblemCatalog
{
    /// <summary>In the order Home shows them.</summary>
    public static IReadOnlyList<TopicInfo> Topics { get; } =
    [
        new(Topic.Internet, "\uE701", L.N("Internet"), L.N("Wi-Fi, cable, websites")),
        new(Topic.SlowPc, "\uE9D9", L.N("Slow PC"), L.N("Speed, startup, battery")),
        new(Topic.Sound, "\uE767", L.N("Sound"), L.N("Speakers, microphone")),
        new(Topic.Storage, "\uEDA2", L.N("Storage"), L.N("Free up space")),
        new(Topic.Devices, "\uE702", L.N("Devices"), L.N("Bluetooth, printer, camera")),
        new(Topic.Screen, "\uE7F4", L.N("Screen"), L.N("Second monitor, wallpaper")),
        new(Topic.Apps, "\uE74D", L.N("Apps"), L.N("Uninstall, default apps")),
        new(Topic.CrashesAndSecurity, "\uEA18", L.N("Crashes and security"), L.N("Blue screens, updates, viruses")),
        new(Topic.Personal, "\uE77B", L.N("Personal settings"), L.N("Password, clock, language")),
        new(Topic.Shortcuts, "\uE765", L.N("Shortcuts"), L.N("Handy keys to know")),
        new(Topic.WindowsTools, "\uE713", L.N("Windows tools"), L.N("Device Manager and more")),
    ];

    public static IReadOnlyList<Problem> In(Topic topic) => All.Where(p => p.Topic == topic).ToList();

    /// <summary>On a tie the earlier entry wins, so specific problems come before general ones ("slow printer" is about the printer).</summary>
    public static IReadOnlyList<Problem> All { get; } =
    [
        // Sound, camera
        new("no-sound", Topic.Sound, "\uE767", L.N("No sound or wrong speaker"), L.N("Choose the right speaker and check the volume."),
            new ProblemTarget.Windows(L.N("Sound settings"), "ms-settings:sound"),
            Strong: "sound audio speaker speakers volume mute muted headphones headset hear 没有声音 没声音 声音 音量 静音 声卡 扬声器 喇叭 音响 耳机",
            Weak: "quiet loud music video 听不到 听不见 音乐",
            Shortcut: L.N("Right-click the speaker icon, then Sound settings")),
        new("microphone", Topic.Sound, "\uE720", L.N("Microphone not working"), L.N("Check which apps may use your microphone."),
            new ProblemTarget.Windows(L.N("Microphone privacy settings"), "ms-settings:privacy-microphone"),
            Strong: "microphone mic 麦克风 话筒 麦",
            Weak: "voice sound audio call calls teams zoom headset hear 声音 录音 语音 通话 会议 说话"),
        new("camera", Topic.Devices, "\uE722", L.N("Camera not working"), L.N("Check which apps may use your camera."),
            new ProblemTarget.Windows(L.N("Camera privacy settings"), "ms-settings:privacy-webcam"),
            Strong: "camera webcam 摄像头 相机",
            Weak: "video call teams zoom 视频 会议"),

        // Internet
        new("slow-internet", Topic.Internet, "\uE701", L.N("Slow or unstable internet"), L.N("Test the connection to see if the problem is your PC, your router or your provider."),
            new ProblemTarget.Page(AppPage.Network),
            Strong: "wifi internet connection network lag ping router online 网络 网速 上网 断网 无线 宽带 路由器 网",
            Weak: "slow unstable buffering offline connect disconnect drops dropping wireless download 慢 卡 卡顿 不稳定 掉线 断线 断开 延迟 连不上 下载"),
        new("websites", Topic.Internet, "\uE774", L.N("Websites won't open"), L.N("Checks your router, DNS and internet, and can clear the DNS cache."),
            new ProblemTarget.Page(AppPage.Network),
            Strong: "website websites webpage dns browser page pages 网站 网页 浏览器",
            Weak: "internet open load loading 打不开 上网"),
        new("ethernet-drops", Topic.Internet, "\uE839", L.N("Ethernet keeps disconnecting"), L.N("Finds power-saving settings that cause drops, and can turn them off for you."),
            new ProblemTarget.Page(AppPage.Network),
            Strong: "ethernet cable lan disconnect disconnecting drops dropping 网线 以太网 有线 断线 掉线 断开",
            Weak: "internet network connection 网络 网卡"),

        new("browser-cache", Topic.Internet, "\uE74D", L.N("Clear browser cache or cookies"), L.N("Press these keys in Edge, Chrome or Firefox, then choose what to clear. Clearing cookies signs you out of websites."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "cache cookie cookies 缓存",
            Weak: "clear delete browser history website 清除 清理 删除 浏览器 网页 历史",
            Shortcut: L.N("Ctrl + Shift + Delete")),

        // Devices
        new("device-not-recognized", Topic.Devices, "\uE772", L.N("A device is not recognized"), L.N("Finds devices with errors and old drivers. It never installs drivers by itself."),
            new ProblemTarget.Page(AppPage.Drivers),
            Strong: "driver drivers usb device recognized mouse keyboard touchpad 驱动 识别 优盘 显卡 鼠标 键盘 触摸板",
            Weak: "hardware graphics update 硬件 设备 网卡 更新 没反应"),
        new("bluetooth", Topic.Devices, "\uE702", L.N("Bluetooth device will not connect"), L.N("Turn Bluetooth on, then add or remove a device."),
            new ProblemTarget.Windows(L.N("Bluetooth settings"), "ms-settings:bluetooth"),
            Strong: "bluetooth pair pairing wireless 蓝牙 配对",
            Weak: "mouse keyboard headphones earbuds connect disconnect 鼠标 键盘 耳机 连不上 连接 断开"),
        new("printer", Topic.Devices, "\uE749", L.N("Printer problems"), L.N("See your printers and scanners, their status and what is waiting to print."),
            new ProblemTarget.Windows(L.N("Printers and scanners"), "ms-settings:printers"),
            Strong: "printer print printing scanner 打印机 打印 扫描仪",
            Weak: "scan paper 扫描"),
        new("screen", Topic.Screen, "\uE7F4", L.N("Screen is blurry, or a second monitor is missing"), L.N("Change the resolution, scale, brightness and second screen."),
            new ProblemTarget.Windows(L.N("Display settings"), "ms-settings:display"),
            Strong: "screen display monitor resolution blurry projector hdmi brightness 屏幕 显示器 显示 分辨率 模糊 投影 亮度 副屏",
            Weak: "second big small text dark cable 太暗 闪烁 外接",
            Shortcut: L.N("Win + P chooses how a second screen is used")),

        // Apps and storage
        new("storage-full", Topic.Storage, "\uEDA2", L.N("Storage is full"), L.N("See what takes up space and remove files you do not need."),
            new ProblemTarget.Windows(L.N("Storage settings"), "ms-settings:storagesense"),
            Strong: "storage space disk full drive 空间 存储 磁盘 硬盘 容量 盘满",
            Weak: "clean cleanup junk files delete 清理 垃圾 删除 文件 满 盘"),
        new("temp-files", Topic.Storage, "\uEA99", L.N("Delete temporary files"), L.N("Choose Temporary files, check the list, then remove what you do not need. Leave Downloads unticked to keep those files."),
            new ProblemTarget.Windows(L.N("Storage settings"), "ms-settings:storagesense"),
            Strong: "temp temporary junk cleanup clean 临时文件 临时 垃圾 清理",
            Weak: "files delete clear space 文件 删除 清除 空间"),
        new("virus", Topic.CrashesAndSecurity, "\uEA18", L.N("Check for viruses"), L.N("Scan the PC and see if your protection is on."),
            new ProblemTarget.Windows(L.N("Windows Security"), "windowsdefender:"),
            Strong: "virus viruses malware antivirus security firewall defender 病毒 杀毒 木马 防火墙 安全",
            Weak: "hack hacked safe scan popup popups 中毒 黑客 扫描 弹窗"),
        new("uninstall-app", Topic.Apps, "\uE74D", L.N("Uninstall an app"), L.N("See every installed app and remove the ones you do not use."),
            new ProblemTarget.Windows(L.N("Installed apps"), "ms-settings:appsfeatures"),
            Strong: "uninstall remove 卸载",
            Weak: "app apps program programs software delete install 软件 程序 应用 删除 安装",
            Shortcut: L.N("Win + I, then Apps")),
        new("default-app", Topic.Apps, "\uE774", L.N("Change the default browser or app"), L.N("Choose which app opens links, PDFs, photos and other files."),
            new ProblemTarget.Windows(L.N("Default apps"), "ms-settings:defaultapps"),
            Strong: "default 默认 打开方式",
            Weak: "browser chrome edge app pdf 浏览器 应用"),

        // Crashes and updates
        new("crashes", Topic.CrashesAndSecurity, "\uE7BA", L.N("Blue screen or sudden restarts"), L.N("Lists crashes, sudden shutdowns and disk errors from the last 30 days."),
            new ProblemTarget.Page(AppPage.Health),
            Strong: "crash bluescreen blue bsod restart reboot shutdown 蓝屏 死机 崩溃 重启 自动关机",
            Weak: "screen error 错误 突然 关机 开机"),
        new("windows-update", Topic.CrashesAndSecurity, "\uE895", L.N("Update Windows"), L.N("Check for updates, or see why an update failed."),
            new ProblemTarget.Windows(L.N("Windows Update"), "ms-settings:windowsupdate"),
            Strong: "update updating upgrade 更新 升级 补丁",
            Weak: "windows patch 系统"),

        // Settings
        new("app-appearance", Topic.Personal, "\uE713", L.N("Change the theme, text size or language of this app"), L.N("Pick a light or dark theme, make text bigger, or switch language."),
            new ProblemTarget.Page(AppPage.Settings),
            Strong: "theme dark font text language 主题 深色 字体 文字 语言",
            Weak: "size big bigger small light mode color colour settings chinese english 大小 字 太小 颜色 中文 英文 设置"),
        new("wallpaper", Topic.Screen, "\uE771", L.N("Change the wallpaper"), L.N("Choose a picture, a colour or a slideshow for your desktop."),
            new ProblemTarget.Windows(L.N("Background settings"), "ms-settings:personalization-background"),
            Strong: "wallpaper background 壁纸 桌面背景",
            Weak: "desktop picture photo 桌面 背景 图片"),
        new("date-time", Topic.Personal, "\uE787", L.N("Date or time is wrong"), L.N("Set the clock and the time zone."),
            new ProblemTarget.Windows(L.N("Date and time settings"), "ms-settings:dateandtime"),
            Strong: "date time clock timezone 时间 日期 时钟 时区",
            Weak: "zone hour 不对"),
        new("password-pin", Topic.Personal, "\uE72E", L.N("Change your password or PIN"), L.N("Change how you sign in to Windows."),
            new ProblemTarget.Windows(L.N("Sign-in options"), "ms-settings:signinoptions"),
            Strong: "password pin passcode fingerprint 密码 指纹 人脸",
            Weak: "sign login lock forgot hello account 登录 忘记 锁屏 开机"),
        new("keyboard-language", Topic.Personal, "\uE765", L.N("Change the keyboard language"), L.N("Add a language or keyboard so you can type in it."),
            new ProblemTarget.Windows(L.N("Language and region settings"), "ms-settings:regionlanguage"),
            Strong: "keyboard language input ime typing layout 键盘 输入法 语言",
            Weak: "type chinese english switch 切换 打字 中文 英文 输入",
            Shortcut: L.N("Win + Space switches the keyboard language")),
        new("notifications", Topic.Apps, "\uEA8F", L.N("Too many notifications"), L.N("Turn notifications off, or choose which apps may send them."),
            new ProblemTarget.Windows(L.N("Notification settings"), "ms-settings:notifications"),
            Strong: "notification notifications popup popups disturb 通知 弹窗 勿扰 提醒",
            Weak: "focus sound ads 消息 广告"),
        new("restore-point", Topic.CrashesAndSecurity, "\uE777", L.N("Create a restore point"), L.N("Save Windows' system settings before a risky change, so you can go back."),
            new ProblemTarget.Windows(L.N("System Protection"), "SystemPropertiesProtection.exe"),
            Strong: "restore restorepoint 还原点 系统还原",
            Weak: "point backup back system 备份 恢复 创建"),
        new("undo-change", Topic.CrashesAndSecurity, "\uE7A7", L.N("Undo a change this app made"), L.N("Lists every change this app made and lets you undo it."),
            new ProblemTarget.Page(AppPage.History),
            Strong: "undo revert reverse 撤销 还原 恢复",
            Weak: "change changes back history 更改 记录"),

        // Shortcuts
        new("screenshot", Topic.Shortcuts, "\uE7A8", L.N("Take a screenshot"), L.N("Select a part of the screen. The picture is copied, ready to paste."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "screenshot snip snipping capture screen printscreen 截图 截屏",
            Weak: "print picture 屏幕 图片",
            Shortcut: L.N("Win + Shift + S")),
        new("clipboard-history", Topic.Shortcuts, "\uE77F", L.N("See things you copied earlier"), L.N("Shows your clipboard history. The first time, Windows asks you to turn it on."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "clipboard copy copied paste 剪贴板 复制 粘贴",
            Weak: "history 历史 记录",
            Shortcut: L.N("Win + V")),
        new("lock-pc", Topic.Shortcuts, "\uE72E", L.N("Lock the PC"), L.N("Do this when you walk away. Your apps stay open."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "lock 锁屏 锁定 锁电脑",
            Weak: "leave away screen 离开 屏幕",
            Shortcut: L.N("Win + L")),
        new("show-desktop", Topic.Shortcuts, "\uE70A", L.N("Show the desktop"), L.N("Hides every window. Press the same keys again to bring them back."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "desktop minimize 桌面 最小化",
            Weak: "hide windows show 隐藏 窗口 显示",
            Shortcut: L.N("Win + D")),
        new("snap-windows", Topic.Shortcuts, "\uE89F", L.N("Put two windows side by side"), L.N("Moves the window to one half of the screen. Then pick another app for the other half."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "snap split side sidebyside 分屏 并排",
            Weak: "window windows two screen half 窗口 两个 屏幕",
            Shortcut: L.N("Win + Left or Right arrow")),
        new("switch-apps", Topic.Shortcuts, "\uE7C4", L.N("Switch between open apps"), L.N("Hold Alt and press Tab until you reach the app you want."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "switch alttab 切换",
            Weak: "apps app windows window open between 应用 窗口 程序",
            Shortcut: L.N("Alt + Tab")),
        new("new-desktop", Topic.Shortcuts, "\uE7C4", L.N("Open a second desktop"), L.N("Keeps work and personal windows apart. Win + Ctrl + Left or Right arrow moves between desktops."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "virtual 虚拟桌面 多桌面",
            Weak: "desktop desktops second new 桌面 第二",
            Shortcut: L.N("Win + Ctrl + D")),
        new("windows-search", Topic.Shortcuts, "\uE721", L.N("Find an app, file or setting"), L.N("Opens Windows search. Start typing what you want."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "search 搜索 查找",
            Weak: "app file files setting windows lost 文件 应用 设置 找不到",
            Shortcut: L.N("Win + S")),
        new("open-files", Topic.Shortcuts, "\uE8B7", L.N("Open your files"), L.N("Opens File Explorer, with your folders and drives."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "explorer folder folders files 资源管理器 文件夹",
            Weak: "file documents downloads open 文件 文档 下载",
            Shortcut: L.N("Win + E")),
        new("windows-settings", Topic.Shortcuts, "\uE713", L.N("Open Windows settings"), L.N("For almost everything you can change in Windows."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "settings 系统设置",
            Weak: "windows setting open options 设置 选项",
            Shortcut: L.N("Win + I")),
        new("quick-settings", Topic.Shortcuts, "\uE9E9", L.N("Change Wi-Fi, volume or brightness quickly"), L.N("Opens the quick buttons at the corner of the screen."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "quicksettings airplane 快速设置 飞行模式",
            Weak: "wifi volume brightness bluetooth quick 音量 亮度 蓝牙 快速",
            Shortcut: L.N("Win + A")),
        new("emoji", Topic.Shortcuts, "\uE76E", L.N("Type emoji and symbols"), L.N("Opens a small window with emoji, symbols and accented letters."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "emoji emojis emoticon symbol symbols 表情 颜文字 符号",
            Weak: "type smiley character special 输入 特殊",
            Shortcut: L.N("Win + . (full stop)")),
        new("voice-typing", Topic.Shortcuts, "\uE720", L.N("Type with your voice"), L.N("Click where you want the text, press the keys, then speak."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "dictate dictation 语音输入 听写",
            Weak: "voice speak speech type typing text 语音 说话 打字",
            Shortcut: L.N("Win + H")),
        new("paste-plain", Topic.Shortcuts, "\uE77F", L.N("Paste without formatting"), L.N("Pastes only the text, without its colours and fonts. Works in browsers and many other apps."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "plain formatting 纯文本 无格式",
            Weak: "paste text format 粘贴 格式",
            Shortcut: L.N("Ctrl + Shift + V")),
        new("reopen-tab", Topic.Shortcuts, "\uE7A7", L.N("Reopen a closed browser tab"), L.N("Works in Edge, Chrome and Firefox. Press it again for older tabs."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "tab tabs reopen 标签页 标签",
            Weak: "closed browser accidentally page 关闭 浏览器 恢复 误关",
            Shortcut: L.N("Ctrl + Shift + T")),
        new("magnifier", Topic.Shortcuts, "\uE8A3", L.N("Zoom in on the screen"), L.N("Press Win + Minus to zoom out, or Win + Esc to stop."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "magnifier magnify zoom 放大镜 放大",
            Weak: "screen big bigger small see text 屏幕 看不清",
            Shortcut: L.N("Win + Plus")),
        new("record-screen", Topic.Shortcuts, "\uE714", L.N("Record the screen"), L.N("Records the app you are using, with Xbox Game Bar. Press again to stop. Videos go to Videos, then Captures."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "record recording 录屏 录制",
            Weak: "screen video capture 屏幕 视频",
            Shortcut: L.N("Win + Alt + R")),
        new("close-window", Topic.Shortcuts, "\uE711", L.N("Close the current app"), L.N("Save your work first. On the desktop it opens the shut down menu."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "close quit 关闭窗口 关闭 退出",
            Weak: "app window exit current 窗口 应用 程序",
            Shortcut: L.N("Alt + F4")),
        new("black-screen", Topic.Shortcuts, "\uE7F4", L.N("Screen is black or stuck"), L.N("Restarts the graphics driver. The screen flickers for a moment, and your apps stay open."),
            new ProblemTarget.ShortcutOnly(),
            Strong: "black blank flicker flickering screen 黑屏 花屏 屏幕",
            Weak: "frozen stuck display graphics 卡住 闪烁 显卡",
            Shortcut: L.N("Win + Ctrl + Shift + B")),

        // Windows tools
        new("device-manager", Topic.WindowsTools, "\uE772", L.N("Device Manager"), L.N("See every device in this PC and its driver."),
            new ProblemTarget.Windows(L.N("Device Manager"), "devmgmt.msc"),
            Strong: "devicemanager devmgmt device manager 设备管理器",
            Weak: "driver drivers hardware 设备 驱动 硬件",
            Shortcut: L.N("Win + X, then Device Manager")),
        new("control-panel", Topic.WindowsTools, "\uE713", L.N("Control Panel"), L.N("The older Windows settings window."),
            new ProblemTarget.Windows(L.N("Control Panel"), "control"),
            Strong: "control panel 控制面板",
            Weak: "settings 设置",
            Shortcut: L.N("Win + R, then type control")),
        new("registry-editor", Topic.WindowsTools, "\uE7BA", L.N("Registry Editor"), L.N("Edits hidden Windows settings. For experts only."),
            new ProblemTarget.Windows(L.N("Registry Editor"), "regedit",
                Warning: L.N("A wrong edit can stop Windows from starting. PC Health Tool cannot see or undo changes you make there.")),
            Strong: "registry regedit 注册表",
            Weak: "edit editor tweak",
            Shortcut: L.N("Win + R, then type regedit")),
        new("disk-management", Topic.WindowsTools, "\uEDA2", L.N("Disk Management"), L.N("Creates, resizes and formats partitions. For experts only."),
            new ProblemTarget.Windows(L.N("Disk Management"), "diskmgmt.msc",
                Warning: L.N("Deleting or formatting a partition erases everything on it. PC Health Tool cannot undo that.")),
            Strong: "partition diskmgmt format management 分区 磁盘管理 格式化",
            Weak: "disk drive 磁盘 硬盘",
            Shortcut: L.N("Win + X, then Disk Management")),

        // General slowness
        new("pc-slow", Topic.SlowPc, "\uE9D9", L.N("PC is slow or an app is frozen"), L.N("Shows what is using your CPU and memory, with a safety label on each app before you end it."),
            new ProblemTarget.Page(AppPage.Processes),
            Strong: "slow frozen freeze freezing hang hanging lagging stuck cpu memory ram task 慢 卡 卡顿 卡死 内存 任务管理器 没反应 无响应",
            Weak: "app open fan hot responding manager 电脑 风扇 发热 软件 程序 打不开 死机",
            Shortcut: L.N("Ctrl + Shift + Esc opens Task Manager")),
        new("pc-takes-long-to-start", Topic.SlowPc, "\uE7E8", L.N("PC takes long to start"), L.N("Lists everything that starts with Windows and lets you turn items off."),
            new ProblemTarget.Page(AppPage.Startup),
            Strong: "startup boot start starting 启动 开机 自启",
            Weak: "slow long forever turn login background 慢 久 后台 登录"),
        new("battery", Topic.SlowPc, "\uE83F", L.N("Battery drains quickly"), L.N("See battery and power options, and when the PC sleeps."),
            new ProblemTarget.Windows(L.N("Power settings"), "ms-settings:powersleep"),
            Strong: "battery power sleep charging charge 电池 充电 电量 睡眠 耗电 掉电 续航",
            Weak: "drain drains 电源 慢 快"),
    ];
}
