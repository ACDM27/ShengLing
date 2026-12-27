import SwiftUI
import AppKit
import AVFoundation
import ApplicationServices

struct Dashboard: View {
    @ObservedObject var c:Controller
    var body:some View{
        HStack(spacing:0){
            VStack(alignment:.leading,spacing:18){
                Image(nsImage:NSApp.applicationIconImage).resizable().frame(width:70,height:70)
                Text("声令桌面").font(.system(size:25,weight:.bold))
                Text("用声音，指挥电脑").foregroundStyle(.mint)
                Spacer()
                Label(c.settings ? "连接与设置":c.execute ? "逐步确认":"演练模式",systemImage:"switch.2").font(.headline)
                Divider().background(Color.white.opacity(0.3))
                Text("⌃ ⌥ 空格\n唤起或结束录音\n\n⌃ ⌥ Esc\n停止任务").lineSpacing(4)
                if !c.shortcut {Text("快捷键冲突，请用菜单栏。").foregroundStyle(.orange)}
                Spacer()
                Text("macOS   /   0.2 预览版").font(.caption).foregroundStyle(.white.opacity(0.7))
            }.padding(26).frame(width:208,alignment:.leading).frame(maxHeight:.infinity).background(Color(red:0.07,green:0.14,blue:0.24)).foregroundStyle(.white)
            VStack(alignment:.leading,spacing:16){
                if c.settings {config.disabled(c.busy)} else {control}
                Spacer(minLength:2)
                ScrollView {Text(c.status).textSelection(.enabled).frame(maxWidth:.infinity,alignment:.leading).padding(12)}.frame(height:80).background(Color.blue.opacity(0.08),in:RoundedRectangle(cornerRadius:12))
                HStack{
                    if c.busy {ProgressView().controlSize(.small);Button("停止"){c.stop()}}
                    else if c.settings {
                        Button("清除本机密钥"){c.reset()}
                        Spacer()
                        Button("保存并进入助手"){c.save()}.buttonStyle(.borderedProminent).disabled(!c.synced)
                    } else {
                        Button("账号与设置"){c.settings=true;c.status="更改后请保存。"}.disabled(c.recording)
                        Spacer()
                        Button("停止任务"){c.stop()}
                    }
                }
            }.padding(28).frame(maxWidth:.infinity,maxHeight:.infinity)
        }.frame(width:820,height:645).background(Color(nsColor:.windowBackgroundColor))
    }
    @ViewBuilder var config:some View{
        Text("连接模型").font(.title.bold())
        Picker("服务",selection:Binding(get:{c.deep},set:{c.change($0)})){
            Text("DeepSeek").tag(true);Text("OpenAI API").tag(false)
        }.pickerStyle(.segmented).labelsHidden()
        HStack{
            SecureField("API Key",text:Binding(get:{c.key},set:{c.key=$0;c.synced=false}))
            Link("获取密钥 ↗",destination:URL(string:c.deep ? "https://platform.deepseek.com/api_keys":"https://platform.openai.com/api-keys")!)
        }
        HStack{
            Button("验证并同步模型"){c.sync()}.disabled(c.key.isEmpty)
            Picker("操作模型",selection:$c.model){ForEach(c.models,id:\.self){Text($0).tag($0)}}.disabled(!c.synced)
        }
        Divider()
        Text("输入方式").font(.headline)
        Picker("转写服务",selection:Binding(get:{c.speech},set:{n in
            c.speech=n;c.speechKey=c.needsSpeechKey ? Vault.load(n==1 ? "DeepSeek":"MiMo"):""
        })){
            Text("仅键盘").tag(0);Text("DeepSeek 语音").tag(1);Text("小米 MiMo").tag(2)
        }.pickerStyle(.segmented).labelsHidden()
        if c.needsSpeechKey {SecureField(c.source+" API Key",text:$c.speechKey)}
        else {Text(c.speech==0 ? "键盘输入无需录音权限。":"语音与看图共用 DeepSeek 密钥。").foregroundStyle(.secondary)}
        Divider()
        Toggle("允许操作主屏幕，每一步先确认",isOn:$c.execute)
        Text("默认仅演练。指令和主屏截图会发至 \(c.provider)，录音会发给所选语音服务，可能产生费用。密钥存入 Mac 钥匙串。").foregroundStyle(.secondary).fixedSize(horizontal:false,vertical:true)
        permissions
    }
    var permissions:some View{
        HStack{
            Button("屏幕录制"){open("ScreenCapture")}
            Button("辅助功能"){open("Accessibility")}
            if c.speech != 0 {Button("麦克风"){open("Microphone")}}
        }
    }
    func open(_ item:String){
        if let url=URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_"+item){NSWorkspace.shared.open(url)}
    }
    @ViewBuilder var control:some View{
        Text("今天想做什么？").font(.title.bold())
        Text(c.model+"   ·   "+c.source).foregroundStyle(.secondary)
        TextField("例如，指出屏幕上的搜索框",text:$c.text,axis:.vertical).lineLimit(3...6).textFieldStyle(.roundedBorder).disabled(c.busy||c.recording)
        HStack{
            if c.speech != 0 {Button(c.recording ? "结束录音":"语音输入"){c.toggle()}.disabled(c.busy)}
            Spacer()
            Button(c.execute ? "开始任务":"预览下一步"){c.submit()}.buttonStyle(.borderedProminent).disabled(c.busy||c.recording||c.text.isEmpty)
        }
        Divider()
        Text("开始时助手会隐藏窗口，请把目标应用放在主屏幕前台。").fixedSize(horizontal:false,vertical:true)
        Text(c.execute ? "核对目标、位置和内容后再点执行。屏幕发生变化时请取消。":"演练仅查看主屏截图并建议下一步，不会操作鼠标和键盘。").foregroundStyle(.secondary).fixedSize(horizontal:false,vertical:true)
        permissions
    }
}

@MainActor final class AppDelegate:NSObject,NSApplicationDelegate{
    static weak var shared:AppDelegate?
    let c=Controller()
    var window:NSWindow!
    var item:NSStatusItem!
    func applicationDidFinishLaunching(_ notification:Notification){
        Self.shared=self
        window=NSWindow(contentRect:NSRect(x:0,y:0,width:820,height:645),styleMask:[.titled,.closable,.miniaturizable],backing:.buffered,defer:false)
        window.isReleasedWhenClosed=false
        window.title="声令桌面"
        window.contentView=NSHostingView(rootView:Dashboard(c:c))
        window.center()
        c.home={ [weak self] in self?.show() }
        item=NSStatusBar.system.statusItem(withLength:NSStatusItem.variableLength)
        c.badge={ [weak self] name in self?.item.button?.image=NSImage(systemSymbolName:name,accessibilityDescription:"声令桌面") }
        c.badge?("waveform")
        let menu=NSMenu()
        for (name,sel) in [("打开声令桌面",#selector(show)),("输入指令",#selector(command)),("停止任务",#selector(halt)),("退出",#selector(exitApp))] {
            let entry=menu.addItem(withTitle:name,action:sel,keyEquivalent:"");entry.target=self
        }
        item.menu=menu
        let bar=NSMenu()
        let appMenu=NSMenu()
        appMenu.addItem(withTitle:"退出声令桌面",action:#selector(NSApplication.terminate(_:)),keyEquivalent:"q")
        let appEntry=NSMenuItem();appEntry.submenu=appMenu;bar.addItem(appEntry)
        let edit=NSMenu(title:"编辑")
        for (title,selector,k) in [("剪切","cut:","x"),("复制","copy:","c"),("粘贴","paste:","v"),("全选","selectAll:","a")] {
            edit.addItem(withTitle:title,action:NSSelectorFromString(selector),keyEquivalent:k)
        }
        let editEntry=NSMenuItem();editEntry.submenu=edit;bar.addItem(editEntry);NSApp.mainMenu=bar
        c.shortcut=registerShortcuts();show()
    }
    @objc func show(){NSApp.activate(ignoringOtherApps:true);window.makeKeyAndOrderFront(nil)}
    @objc func command(){c.toggle()}
    @objc func halt(){c.stop();show()}
    @objc func exitApp(){NSApp.terminate(nil)}
    func hotkey(_ n:UInt32){ if n==2 {halt()}else{command()} }
    func applicationShouldHandleReopen(_ app:NSApplication,hasVisibleWindows flag:Bool)->Bool{show();return true}
    func applicationWillTerminate(_ note:Notification){c.stop()}
}

@main struct Launcher {
    @MainActor static func main(){
        if CommandLine.arguments.contains("--self-check"){
            let ids=Service.filter([["id":"deepseek-flash","input_modalities":["image","text"]],["id":"text","input_modalities":["text"]]],deep:true)
            precondition(ids==["deepseek-flash"])
            let step=try! Step.parse(#"{"action":"click","x":140,"y":80,"note":"测试"}"#,width:1440,height:900)
            let frame=Frame(image:Data(),width:1440,height:900,bounds:CGRect(x:0,y:0,width:2880,height:1800),pid:0)
            precondition(frame.point(step)==CGPoint(x:280,y:160))
            for raw in [#"{"action":"click","x":1440,"y":30,"note":"越界"}"#,#"{"action":"shell","note":"拒绝"}"#,#"{"action":"type","text":"a\nb","note":"换行"}"#] {
                precondition((try? Step.parse(raw,width:1440,height:900))==nil)
            }
            print("PASS: model discovery, point scaling, action limits");return
        }
        let app=NSApplication.shared
        if CommandLine.arguments.count==3 && CommandLine.arguments[1]=="--preview-ui" {
            app.setActivationPolicy(.accessory)
            let controller=Controller(preview:true)
            controller.settings=true
            let view=NSHostingView(rootView:Dashboard(c:controller))
            let win=NSWindow(contentRect:NSRect(x:0,y:0,width:820,height:645),styleMask:[.borderless],backing:.buffered,defer:false)
            win.contentView=view
            win.orderFrontRegardless()
            RunLoop.current.run(until:Date().addingTimeInterval(0.65))
            view.layoutSubtreeIfNeeded()
            guard let rep=view.bitmapImageRepForCachingDisplay(in:view.bounds) else { fatalError("No window bitmap") }
            view.cacheDisplay(in:view.bounds,to:rep)
            let png=rep.representation(using:.png,properties:[:])!
            try! png.write(to:URL(fileURLWithPath:CommandLine.arguments[2]))
            print("PASS: settings window",rep.pixelsWide,rep.pixelsHigh)
            return
        }
        let delegate=AppDelegate()
        app.delegate=delegate;app.setActivationPolicy(.regular)
        withExtendedLifetime(delegate){app.run()}
    }
}
