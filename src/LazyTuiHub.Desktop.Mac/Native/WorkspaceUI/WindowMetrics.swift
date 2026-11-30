import SwiftUI

struct WindowMetrics: NSViewRepresentable {
    let resize: (CGFloat) -> Void
    func makeNSView(context: Context) -> Observer { Observer(resize: resize) }
    func updateNSView(_ view: Observer, context: Context) {}
    final class Observer: NSView {
        let resize: (CGFloat) -> Void
        init(resize: @escaping (CGFloat) -> Void) {
            self.resize = resize
            super.init(frame: .zero)
        }
        required init?(coder: NSCoder) { nil }
        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            NotificationCenter.default.removeObserver(self)
            if let window {
                NotificationCenter.default.addObserver(
                    self, selector: #selector(measure), name: NSWindow.didResizeNotification, object: window)
                DispatchQueue.main.async { [weak self] in self?.measure() }
            }
        }
        @objc private func measure() { if let window { resize(window.frame.width) } }
    }
}
