import AppKit
import ScreenCaptureKit
import Carbon.HIToolbox

private let keyHandler:EventHandlerUPP = { _, event, _ in
    guard let event=event else{return OSStatus(eventNotHandledErr)}
    var id=EventHotKeyID()
    guard GetEventParameter(event,EventParamName(kEventParamDirectObject),EventParamType(typeEventHotKeyID),nil,MemoryLayout<EventHotKeyID>.size,nil,&id)==noErr else{return OSStatus(eventNotHandledErr)}
    let value=id.id
    DispatchQueue.main.async {AppDelegate.shared?.hotkey(value)}
    return noErr
}
func registerShortcuts() -> Bool {
    var kind=EventTypeSpec(eventClass:OSType(kEventClassKeyboard),eventKind:UInt32(kEventHotKeyPressed))
    guard InstallEventHandler(GetApplicationEventTarget(),keyHandler,1,&kind,nil,nil)==noErr else{return false}
    var ok=true
    for (index,key) in [kVK_Space,kVK_Escape].enumerated(){
        var ref:EventHotKeyRef?
        let id=EventHotKeyID(signature:0x534C4E47,id:UInt32(index+1))
        if RegisterEventHotKey(UInt32(key),UInt32(controlKey|optionKey),id,GetApplicationEventTarget(),0,&ref) != noErr {ok=false}
    }
    return ok
}
struct Frame {
    let image:Data
    let width:Int
    let height:Int
    let bounds:CGRect
    let pid:pid_t
    @MainActor static func get() async throws ->Frame{
        guard CGPreflightScreenCaptureAccess() else {
            CGRequestScreenCaptureAccess()
            throw Problem("请在隐私与安全性中允许屏幕录制，然后退出并重新打开声令桌面。")
        }
        let main=CGMainDisplayID()
        let rect=CGDisplayBounds(main)
        let content=try await SCShareableContent.excludingDesktopWindows(false,onScreenWindowsOnly:true)
        guard let d=content.displays.first(where:{$0.displayID==main}) else{throw Problem("未找到主屏幕。")}
        let own=content.applications.filter{$0.processID==ProcessInfo.processInfo.processIdentifier}
        let filter=SCContentFilter(display:d,excludingApplications:own,exceptingWindows:[])
        let c=SCStreamConfiguration()
        c.width=min(1440,Int(rect.width))
        c.height=Int(Double(c.width)*Double(rect.height/rect.width))
        c.showsCursor=false
        let pid=NSWorkspace.shared.frontmostApplication?.processIdentifier ?? -1
        let shot=try await SCScreenshotManager.captureImage(contentFilter:filter,configuration:c)
        guard let jpeg=NSBitmapImageRep(cgImage:shot).representation(using:.jpeg,properties:[.compressionFactor:0.82]) else{throw Problem("截图编码失败。")}
        return Frame(image:jpeg,width:shot.width,height:shot.height,bounds:rect,pid:pid)
    }
    func point(_ s:Step)->CGPoint{
        CGPoint(x:bounds.minX+CGFloat(s.x ?? 0)*bounds.width/CGFloat(width),y:bounds.minY+CGFloat(s.y ?? 0)*bounds.height/CGFloat(height))
    }
    @MainActor func act(_ s:Step) throws{
        guard AXIsProcessTrusted() else{throw Problem("实际操作需要在系统设置中允许辅助功能。")}
        guard CGDisplayBounds(CGMainDisplayID())==bounds,pid>0,pid==NSWorkspace.shared.frontmostApplication?.processIdentifier else{throw Problem("目标应用或显示器已变化，未执行。")}
        let src=CGEventSource(stateID:.combinedSessionState)
        func post(_ event:CGEvent?) throws{
            guard let event=event else{throw Problem("系统无法创建输入事件。")}
            event.flags=[]
            event.post(tap:.cghidEventTap)
        }
        switch s.action{
        case "click","double":
            let p=point(s)
            guard bounds.contains(p) else{throw Problem("点击超出主屏幕。")}
            for n in 1...(s.action=="double" ? 2 : 1){
                for type in [CGEventType.leftMouseDown,CGEventType.leftMouseUp] {
                    let e=CGEvent(mouseEventSource:src,mouseType:type,mouseCursorPosition:p,mouseButton:.left)
                    e?.setIntegerValueField(.mouseEventClickState,value:Int64(n))
                    try post(e)
                }
            }
        case "type":
            var units=[UniChar]()
            func flush() throws {
                guard !units.isEmpty else{return}
                for down in [true,false]{
                    let e=CGEvent(keyboardEventSource:src,virtualKey:0,keyDown:down)
                    units.withUnsafeBufferPointer { ptr in
                        if let base=ptr.baseAddress{e?.keyboardSetUnicodeString(stringLength:ptr.count,unicodeString:base)}
                    }
                    try post(e)
                }
                units.removeAll()
            }
            for scalar in (s.text ?? "").unicodeScalars {
                if units.count>=18 {try flush()}
                units.append(contentsOf:String(scalar).utf16)
            }
            try flush()
        case "enter":
            for down in [true,false]{try post(CGEvent(keyboardEventSource:src,virtualKey:CGKeyCode(kVK_Return),keyDown:down))}
        case "scrollDown","scrollUp":
            try post(CGEvent(scrollWheelEvent2Source:src,units:.line,wheelCount:1,wheel1:s.action=="scrollDown" ? -6:6,wheel2:0,wheel3:0))
        default:throw Problem("未知操作，已停止。")
        }
    }
}
