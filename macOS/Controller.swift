import SwiftUI
import AVFoundation
import ApplicationServices

@MainActor final class Controller:ObservableObject {
    @Published var deep=true
    @Published var model="deepseek-flash"
    @Published var models=["deepseek-flash"]
    @Published var key=""
    @Published var speech=0
    @Published var speechKey=""
    @Published var execute=false
    @Published var text=""
    @Published var status="设置模型后，可先用键盘试一条指令。"
    @Published var busy=false
    @Published var recording=false
    @Published var synced=false
    @Published var settings=true
    @Published var shortcut=true
    var home:(()->Void)?
    var badge:((String)->Void)?
    var task:Task<Void,Never>?
    var serial=0
    var timer:Timer?
    var rec:AVAudioRecorder?
    var file:URL?
    var lastVoice=0.0
    var voiced=0
    var service:Service {Service(deep:deep,model:model,key:key)}
    let prefs=UserDefaults.standard
    var provider:String {deep ? "DeepSeek":"OpenAI"}
    var needsSpeechKey:Bool {speech==2 || (speech==1 && !deep)}
    var source:String {["键盘","DeepSeek 语音","小米 MiMo"][speech]}
    init(preview:Bool=false){
        if !preview && prefs.bool(forKey:"configured"){
            deep=prefs.bool(forKey:"deep")
            model=prefs.string(forKey:"model") ?? "deepseek-flash"
            models=[model]
            speech=max(0,min(2,prefs.integer(forKey:"speech")))
            execute=prefs.bool(forKey:"execute")
            key=Vault.load(provider)
            if needsSpeechKey {speechKey=Vault.load(speech==1 ? "DeepSeek":"MiMo")}
            synced = !key.isEmpty
            settings = !synced || (needsSpeechKey && speechKey.isEmpty)
            status=settings ? "请重新连接服务。":"已就绪 · "+model
        }
    }
    func change(_ d:Bool){
        guard d != deep else{return}
        deep=d;key=Vault.load(provider);synced=false
        model=d ? "deepseek-flash":"gpt-4.1";models=[model]
        speech=d ? 1:0;speechKey="";status="请验证并同步模型。"
    }
    func start(_ op:@escaping @MainActor () async throws->Void){
        guard !busy else{return}
        busy=true;serial+=1;let id=serial
        task=Task { @MainActor in
            do {try await op()}
            catch {if serial==id {status=error.localizedDescription;home?()}}
            if serial==id {busy=false;task=nil;if !recording {badge?("waveform")}}
        }
    }
    func sync(){
        key=key.trimmingCharacters(in:.whitespacesAndNewlines)
        synced=false;status="正在获取模型列表…"
        start { [self] in
            let ids=try await service.models()
            try Task.checkCancellation()
            models=ids
            if !ids.contains(model){model=ids[0]}
            synced=true;status="已同步 \(ids.count) 个候选模型。请选择支持图片的模型。"
        }
    }
    func save(){
        guard synced && !key.isEmpty else{status="请先验证密钥。";return}
        speechKey=speechKey.trimmingCharacters(in:.whitespacesAndNewlines)
        guard !needsSpeechKey || !speechKey.isEmpty else{status="请填写转写密钥，或选择键盘。";return}
        do{
            try Vault.save(provider,key)
            if needsSpeechKey{try Vault.save(speech==1 ? "DeepSeek":"MiMo",speechKey)}
            prefs.set(deep,forKey:"deep");prefs.set(model,forKey:"model");prefs.set(speech,forKey:"speech");prefs.set(execute,forKey:"execute");prefs.set(true,forKey:"configured")
            settings=false;status="设置已保存 · "+model
        }catch{status=error.localizedDescription}
    }
    func reset(){
        for id in ["DeepSeek","OpenAI","MiMo"]{Vault.remove(id)}
        prefs.removeObject(forKey:"configured")
        key="";speechKey="";synced=false;execute=false;settings=true;status="请重新配置。"
    }
    func stop(){
        serial+=1;task?.cancel();task=nil;busy=false
        clearAudio();badge?("waveform");status="已停止"
        if NSApp.modalWindow != nil {NSApp.abortModal()}
    }
    func clearAudio(){
        timer?.invalidate();timer=nil;rec?.stop();rec=nil;recording=false
        if let url=file{try? FileManager.default.removeItem(at:url)}
        file=nil
    }
    func toggle(){
        if recording {finishAudio();return}
        if busy{return}
        if settings || speech==0{home?();return}
        start { [self] in
            guard await AVCaptureDevice.requestAccess(for:.audio) else{throw Problem("未获麦克风权限，可改为键盘输入。")}
            try Task.checkCancellation()
            let url=FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString+".wav")
            file=url
            do{
                let r=try AVAudioRecorder(url:url,settings:[AVFormatIDKey:kAudioFormatLinearPCM,AVSampleRateKey:16000,AVNumberOfChannelsKey:1,AVLinearPCMBitDepthKey:16,AVLinearPCMIsBigEndianKey:false,AVLinearPCMIsFloatKey:false])
                r.isMeteringEnabled=true
                guard r.record() else{throw Problem("麦克风没有启动，请检查录音权限。")}
                rec=r;voiced=0;lastVoice=0;recording=true;status="正在听，停顿后自动转写…";badge?("mic.fill")
                timer=Timer.scheduledTimer(withTimeInterval:0.1,repeats:true){[weak self] _ in
                    Task { @MainActor in self?.meter() }
                }
            }catch{clearAudio();throw error}
        }
    }
    func meter(){
        guard let r=rec else{return}
        r.updateMeters()
        if r.averagePower(forChannel:0) > -40 {voiced+=1;lastVoice=r.currentTime}
        if voiced>=2 && r.currentTime-lastVoice>1.3 {finishAudio()}
        else if r.currentTime>=45 || (!r.isRecording) || (r.currentTime>9 && voiced<2) {
            clearAudio();status="录音超时或未识别到语音，请重试。";badge?("waveform");home?()
        }
    }
    func finishAudio(){
        guard let url=file else{return}
        rec?.stop()
        let data=try? Data(contentsOf:url);clearAudio()
        guard let bytes=data,voiced>=2 else {badge?("waveform");status="未检测到语音";home?();return}
        status="正在转写…";badge?("ellipsis.circle")
        start { [self] in
            let value=try await service.transcript(bytes,mimo:speech==2,speechKey:needsSpeechKey ? speechKey:key)
            try Task.checkCancellation()
            let command=value.trimmingCharacters(in:.whitespacesAndNewlines)
            guard !command.isEmpty, command.count<=600 else{throw Problem("指令为空或过长。")}
            text=command
            try await run(command)
        }
    }
    func submit(){
        let s=text.trimmingCharacters(in:.whitespacesAndNewlines)
        guard !s.isEmpty,s.count<=600,!recording,!settings else{status="请输入 1 至 600 个字符。";return}
        start { [self] in try await run(s) }
    }
    func run(_ s:String) async throws{
        if execute && !AXIsProcessTrusted(){throw Problem("请先在「系统设置 → 隐私与安全性 → 辅助功能」允许声令桌面。")}
        status="正在查看主屏幕…";badge?("eye")
        NSApp.hide(nil)
        try await Task.sleep(nanoseconds:650_000_000)
        var history=[String]()
        var same=""
        for _ in 0..<10{
            try Task.checkCancellation()
            let frame=try await Frame.get()
            let step=try await service.plan(s,jpeg:frame.image,width:frame.width,height:frame.height,history:history)
            try Task.checkCancellation()
            let label=["click":"点击","double":"双击","type":"输入文字","enter":"按下回车","scrollDown":"下滚","scrollUp":"上滚","wait":"稍后重看","ask":"需要补充","done":"结果"][step.action]!
            var summary=label+" · "+step.note
            if step.action=="type"{summary+="\n"+(step.text ?? "")}
            if ["click","double"].contains(step.action){
                let p=frame.point(step);summary+="\n位置（\(Int(p.x)), \(Int(p.y))）"
            }
            if step.action=="ask" || step.action=="done" || !execute {
                status=(execute ? "":"演练 · 未执行\n")+summary;home?();return
            }
            let signature="\(step.action):\(step.x ?? -1):\(step.y ?? -1):\(step.text ?? "")"
            guard signature != same else{throw Problem("连续动作重复，已暂停。请核对屏幕后重新下达指令。")}
            same=signature
            if step.action != "wait" {
                guard frame.pid==NSWorkspace.shared.frontmostApplication?.processIdentifier else{throw Problem("目标应用已切换，请重试。")}
                let target=NSRunningApplication(processIdentifier:frame.pid)
                let dialog=NSAlert()
                dialog.messageText="允许在「\(target?.localizedName ?? "当前应用")」执行这一步？"
                dialog.informativeText="你的指令：\(s)\n\n"+summary
                dialog.addButton(withTitle:"停止")
                dialog.addButton(withTitle:"执行这一步")
                dialog.buttons[0].keyEquivalent="\r"
                dialog.buttons[1].keyEquivalent=""
                let preview=NSImageView(frame:NSRect(x:0,y:0,width:380,height:218))
                if let img=NSImage(data:frame.image){
                    if let x=step.x,let y=step.y,["click","double"].contains(step.action){
                        img.size=NSSize(width:frame.width,height:frame.height)
                        img.lockFocus()
                        NSColor.systemRed.setStroke()
                        let ring=NSBezierPath(ovalIn:NSRect(x:x-17,y:frame.height-y-17,width:34,height:34))
                        ring.lineWidth=4;ring.stroke();img.unlockFocus()
                    }
                    preview.imageScaling = .scaleProportionallyUpOrDown;preview.image=img
                }
                dialog.accessoryView=preview
                NSApp.unhideWithoutActivation();NSApp.activate(ignoringOtherApps:true)
                let answer=dialog.runModal()
                try Task.checkCancellation()
                guard answer == .alertSecondButtonReturn else{status="已取消";home?();return}
                NSApp.hide(nil);target?.activate(options:[])
                try await Task.sleep(nanoseconds:450_000_000)
                try frame.act(step)
            }
            history.append(summary);try await Task.sleep(nanoseconds:950_000_000)
        }
        throw Problem("已到单次任务的 10 步上限。")
    }
}
