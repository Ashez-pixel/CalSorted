import SwiftUI
import WebKit

@main
struct CalSortedApp: App {
    @AppStorage("calendarOrigin") private var origin = ""
    @State private var editing = false

    var body: some Scene {
        WindowGroup {
            if !origin.isEmpty, let url = URL(string: origin), url.scheme == "https", !editing {
                VStack(spacing: 0) {
                    HStack {
                        Spacer()
                        Button("连接设置") { editing = true }
                            .font(.footnote)
                    }.padding(.horizontal)
                    CalendarPage(url: url)
                }
            } else {
                ConnectionForm(initial: origin) { address in
                    origin = address
                    editing = false
                }
            }
        }
    }
}

struct ConnectionForm: View {
    @State private var address: String
    @State private var error = ""
    let save: (String) -> Void
    init(initial: String, save: @escaping (String) -> Void) {
        _address = State(initialValue: initial)
        self.save = save
    }
    var body: some View {
        NavigationStack {
            Form {
                Section("Windows 日历服务") {
                    TextField("https://电脑名.网络名.ts.net", text: $address)
                        .textInputAutocapitalization(.never).autocorrectionDisabled()
                        .keyboardType(.URL)
                    Button("连接日历") {
                        let input = address.trimmingCharacters(in: .whitespacesAndNewlines)
                        guard var url = URLComponents(string: input), url.scheme == "https",
                              url.host?.hasSuffix(".ts.net") == true,
                              url.user == nil, url.password == nil,
                              url.query == nil, url.fragment == nil, url.path == "" || url.path == "/"
                        else { error = "请输入 Tailscale Serve 给出的 HTTPS 根地址。"; return }
                        url.path = "/"
                        guard let target = url.url else { return }
                        save(target.absoluteString)
                    }
                    if !error.isEmpty { Text(error).foregroundStyle(.red) }
                }
            }.navigationTitle("CalSorted")
        }
    }
}

struct CalendarPage: UIViewRepresentable {
    let url: URL
    func makeCoordinator() -> Coordinator { Coordinator(url) }
    func makeUIView(context: Context) -> WKWebView {
        let view = WKWebView()
        view.navigationDelegate = context.coordinator
        view.uiDelegate = context.coordinator
        view.load(URLRequest(url: url))
        return view
    }
    func updateUIView(_ view: WKWebView, context: Context) {}
    final class Coordinator: NSObject, WKNavigationDelegate, WKUIDelegate {
        let origin: URL
        init(_ origin: URL) { self.origin = origin }
        func webView(_ webView: WKWebView, decidePolicyFor action: WKNavigationAction,
                     decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
            let target = action.request.url
            decisionHandler(target?.scheme == origin.scheme && target?.host == origin.host &&
                            target?.port == origin.port ? .allow : .cancel)
        }
        func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!,
                     withError error: Error) {
            guard (error as NSError).code != NSURLErrorCancelled else { return }
            let notice = UIAlertController(title: "暂时无法连接日历", message: "请确认电脑在线、手机已连接 Tailscale，然后重试。", preferredStyle: .alert)
            notice.addAction(UIAlertAction(title: "重试", style: .default) { _ in webView.load(URLRequest(url: self.origin)) })
            notice.addAction(UIAlertAction(title: "关闭", style: .cancel))
            presenter(webView)?.present(notice, animated: true)
        }
        private func presenter(_ view: UIView) -> UIViewController? {
            var vc = view.window?.rootViewController
            while let presented = vc?.presentedViewController { vc = presented }
            return vc
        }
        func webView(_ webView: WKWebView, runJavaScriptConfirmPanelWithMessage message: String,
                     initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping (Bool) -> Void) {
            guard let vc = presenter(webView) else { completionHandler(false); return }
            let dialog = UIAlertController(title: "确认日程变更", message: message, preferredStyle: .alert)
            dialog.addAction(UIAlertAction(title: "取消", style: .cancel) { _ in completionHandler(false) })
            dialog.addAction(UIAlertAction(title: "确认", style: .default) { _ in completionHandler(true) })
            vc.present(dialog, animated: true)
        }
    }
}
