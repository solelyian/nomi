import SwiftUI
import NomiCore

extension Notification.Name {
    static let nomiCompactTabDidChange = Notification.Name("nomi.compactTabDidChange")
    static let nomiOpenConversation = Notification.Name("nomi.openConversation")
    static let nomiOpenTranscription = Notification.Name("nomi.openTranscription")
    static let nomiTranscriptScreenVisible = Notification.Name("nomi.transcriptScreenVisible")
}

@main
struct NomiApp: App {
    @StateObject private var state = AppState()

    var body: some Scene {
        WindowGroup {
            RootView()
                .environmentObject(state)
                .font(.nomi(.body))
                .tint(NomiTheme.accent)
        }
    }
}

enum AppSection: String, CaseIterable, Identifiable {
    case today, board, conversation, library

    var id: String { rawValue }

    var title: String {
        switch self {
        case .today: "Aujourd'hui"
        case .board: "Tableau"
        case .conversation: "Nomi"
        case .library: "Bibliothèque"
        }
    }

    var icon: String {
        switch self {
        case .today: "sun.max"
        case .board: "checklist"
        case .conversation: "bubble.left.and.bubble.right.fill"
        case .library: "rectangle.stack"
        }
    }

    @ViewBuilder
    var view: some View {
        switch self {
        case .today: HomeView()
        case .board: BoardView()
        case .conversation: ConversationView()
        case .library: LibraryView()
        }
    }
}

enum NomiDetailDestination: Hashable {
    case routines, transcript, library, settings, gemma, focus
    case revisionSheet(UUID)
}

struct RootView: View {
    @EnvironmentObject private var state: AppState
    @Environment(\.horizontalSizeClass) private var horizontalSizeClass
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.scenePhase) private var scenePhase
    @State private var section: AppSection? = .today
    @State private var columnVisibility: NavigationSplitViewVisibility = .doubleColumn
    @State private var detailPath = NavigationPath()
    @AppStorage("nomi.didCompleteOnboarding") private var didCompleteOnboarding = false

    var body: some View {
        Group {
            if horizontalSizeClass == .regular {
                NavigationSplitView(columnVisibility: $columnVisibility) {
                    IPadSidebar(section: $section, detailPath: $detailPath)
                } detail: {
                    NavigationStack(path: $detailPath) {
                        (section ?? .today).view
                            .frame(maxWidth: .infinity)
                            .navigationTitle("")
                            .navigationBarTitleDisplayMode(.inline)
                            .navigationDestination(for: NomiDetailDestination.self) { destination in
                                switch destination {
                                case .routines: RoutinesView()
                                case .transcript: LiveTranscriptionView()
                                case .library: LibraryView()
                                case .settings: SettingsView()
                                case .gemma: GemmaSettingsView()
                                case .focus: FocusView()
                                case .revisionSheet(let id):
                                    if let sheet = state.revisionSheets.first(where: { $0.id == id }) {
                                        StoredSheetDetail(sheet: sheet)
                                    } else {
                                        LibraryView()
                                    }
                                }
                            }
                    }
                    .background(NomiAmbientBackground())
                    .id(section ?? .today)
                    .onChange(of: section) { _, _ in
                        detailPath = NavigationPath()
                    }
                }
                .background(NomiAmbientBackground())
                .overlay(alignment: .bottom) {
                    TranscriptionCapsule()
                        .padding(.bottom, 24)
                }
                .onReceive(NotificationCenter.default.publisher(for: .nomiOpenTranscription)) { _ in
                    section = .library
                    DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) {
                        detailPath.append(NomiDetailDestination.transcript)
                    }
                }
            } else {
                RootTabView()
            }
        }
        .nomiTopEdgeProtection()
        .onReceive(NotificationCenter.default.publisher(for: .nomiOpenConversation)) { _ in
            section = .conversation
        }
        .fullScreenCover(isPresented: Binding(
            get: { !didCompleteOnboarding },
            set: { _ in }
        )) {
            OnboardingFlowView {
                didCompleteOnboarding = true
            }
        }
        .onChange(of: scenePhase) { _, phase in
            if phase == .background {
                Task { await state.gemmaRuntime.unload() }
            }
            if phase == .active {
                // Un focus oublié application fermée est terminé honnêtement au retour.
                state.enforceFocusCap()
            }
        }
    }
}

enum CompactTab: String, CaseIterable, Identifiable {
    case today, board, conversation, library

    var id: String { rawValue }

    var title: String {
        switch self {
        case .today: "Aujourd'hui"
        case .board: "Tableau"
        case .conversation: "Nomi"
        case .library: "Bibliothèque"
        }
    }

    var icon: String {
        switch self {
        case .today: "sun.max"
        case .board: "checklist"
        case .conversation: "bubble.left.and.bubble.right"
        case .library: "rectangle.stack"
        }
    }

    @ViewBuilder
    var view: some View {
        switch self {
        case .today: HomeView()
        case .board: BoardView()
        case .conversation: ConversationView()
        case .library: LibraryView()
        }
    }
}

struct RootTabView: View {
    @EnvironmentObject private var state: AppState
    @State private var selection: CompactTab = .today
    @State private var libraryPath = NavigationPath()

    var body: some View {
        TabView(selection: $selection) {
            ForEach(CompactTab.allCases) { tab in
                NavigationStack(path: tab == .library ? $libraryPath : .constant(NavigationPath())) {
                    tab.view
                        .navigationTitle("")
                        .navigationBarTitleDisplayMode(.inline)
                        .navigationDestination(for: NomiDetailDestination.self) { destination in
                            switch destination {
                            case .routines: RoutinesView()
                            case .transcript: LiveTranscriptionView()
                            case .library: LibraryView()
                            case .settings: SettingsView()
                            case .gemma: GemmaSettingsView()
                            case .focus: FocusView()
                            case .revisionSheet(let id):
                                if let sheet = state.revisionSheets.first(where: { $0.id == id }) {
                                    StoredSheetDetail(sheet: sheet)
                                } else {
                                    LibraryView()
                                }
                            }
                        }
                        .nomiNavigationBarHidden()
                }
                .tabItem {
                    Label(tab.title, systemImage: tab.icon)
                }
                .tag(tab)
            }
        }
        .background(NomiAmbientBackground())
        .onChange(of: selection) { _, newValue in
            NotificationCenter.default.post(name: .nomiCompactTabDidChange, object: newValue)
        }
        .onReceive(NotificationCenter.default.publisher(for: .nomiOpenConversation)) { _ in
            selection = .conversation
        }
        .overlay(alignment: .bottom) {
            TranscriptionCapsule()
                .padding(.bottom, usesComposer(selection) ? 168 : 96)
        }
        .onReceive(NotificationCenter.default.publisher(for: .nomiOpenTranscription)) { _ in
            selection = .library
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) {
                if libraryPath.isEmpty {
                    libraryPath.append(NomiDetailDestination.transcript)
                }
            }
        }
    }

    private func usesComposer(_ tab: CompactTab) -> Bool {
        tab == .today || tab == .conversation
    }
}

// MARK: — Capsule transcription globale

struct TranscriptionCapsule: View {
    @EnvironmentObject private var state: AppState

    var body: some View {
        TranscriptionCapsuleInner(model: state.liveTranscriptionModel)
    }
}

private struct TranscriptionCapsuleInner: View {
    @ObservedObject var model: LiveTranscriptionViewModel
    @State private var transcriptScreenVisible = false

    var body: some View {
        Group {
            if (model.state == .recording || model.state == .paused) && !transcriptScreenVisible {
            TimelineView(.periodic(from: .now, by: 1)) { context in
                HStack(spacing: 10) {
                    Circle()
                        .fill(model.state == .recording ? Color(red: 0.91, green: 0.36, blue: 0.25) : Color(red: 0.91, green: 0.36, blue: 0.25).opacity(0.45))
                        .frame(width: 9, height: 9)
                        .overlay(Circle().stroke(Color(red: 0.91, green: 0.36, blue: 0.25).opacity(model.state == .recording ? 0.3 : 0), lineWidth: 4))
                        .accessibilityHidden(true)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(model.state == .recording ? "Transcription en cours" : "Transcription en pause")
                            .font(.nomi(.subheadline, weight: .semibold))
                            .foregroundStyle(Color(red: 0.96, green: 0.95, blue: 0.92))
                        Text("Toucher pour ouvrir")
                            .font(.nomi(.caption2))
                            .foregroundStyle(Color(red: 0.96, green: 0.95, blue: 0.92).opacity(0.62))
                    }
                    Spacer(minLength: 8)
                    Text(formatElapsed(model.elapsed, at: context.date))
                        .font(.system(.subheadline, design: .monospaced))
                        .foregroundStyle(Color(red: 0.96, green: 0.95, blue: 0.92))
                    Button {
                        if model.state == .recording {
                            model.pause()
                        } else {
                            Task { await model.resume() }
                        }
                    } label: {
                        Image(systemName: model.state == .recording ? "pause.fill" : "play.fill")
                            .font(.system(size: 11, weight: .bold))
                            .foregroundStyle(Color(red: 0.96, green: 0.95, blue: 0.92))
                            .frame(width: 30, height: 30)
                            .background(Color.white.opacity(0.14), in: Circle())
                            .contentShape(Circle())
                    }
                    .buttonStyle(.plain)
                    .accessibilityLabel(model.state == .recording ? "Mettre la transcription en pause" : "Reprendre la transcription")
                }
                .padding(.horizontal, 14)
                .padding(.vertical, 10)
                .background(Color(red: 0.14, green: 0.13, blue: 0.12).opacity(0.92), in: Capsule(style: .continuous))
                .shadow(color: .black.opacity(0.3), radius: 11, y: 4)
                .padding(.horizontal, 14)
                .contentShape(Capsule())
                .onTapGesture {
                    NotificationCenter.default.post(name: .nomiOpenTranscription, object: nil)
                }
                .accessibilityElement(children: .combine)
                .accessibilityLabel("Transcription en cours, \(formatElapsed(model.elapsed, at: context.date))")
                .accessibilityHint("Double-toucher pour ouvrir la transcription")
            }
            .transition(.move(edge: .bottom).combined(with: .opacity))
            }
        }
        .onReceive(NotificationCenter.default.publisher(for: .nomiTranscriptScreenVisible)) { note in
            transcriptScreenVisible = (note.object as? Bool) == true
        }
    }

    private func formatElapsed(_ value: TimeInterval, at date: Date) -> String {
        let total = Int(value)
        if total < 3600 { return String(format: "%02d:%02d", total / 60, total % 60) }
        return String(format: "%d:%02d:%02d", total / 3600, total % 3600 / 60, total % 60)
    }
}


/// Premier lancement en deux temps : l'accueil existant (principes, langue)
/// puis les choix d'adaptation — comment lire les nombres, les repères du
/// jour — le cœur de la promesse produit. Chaque choix reste réversible.
private struct OnboardingFlowView: View {
    @EnvironmentObject private var state: AppState
    @State private var step = 0
    let finish: () -> Void

    var body: some View {
        if step == 0 {
            OnboardingView {
                withAnimation { step = 1 }
            }
        } else {
            AdaptationSetupView(finish: finish)
        }
    }
}

struct OnboardingView: View {
    @EnvironmentObject private var state: AppState
    let finish: () -> Void

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 18) {
                    header
                    principles
                    languagePanel
                }
                .padding(.horizontal, 22)
                .padding(.top, 22)
                .padding(.bottom, 12)
            }
            .safeAreaInset(edge: .bottom, spacing: 0) {
                Button("Commencer", systemImage: "arrow.right") { finish() }
                    .buttonStyle(.nomiPrimary)
                    .controlSize(.large)
                    .frame(maxWidth: .infinity)
                    .padding(.horizontal, 22)
                    .padding(.top, 10)
                    .padding(.bottom, 12)
                    .background(NomiTheme.canvas.opacity(0.92))
            }
            .nomiScreenBackground()
            .nomiTopEdgeProtection()
            .nomiNavigationBarHidden()
        }
    }

    private var header: some View {
        VStack(alignment: .leading, spacing: 9) {
            Text("n.")
                .font(.system(size: 20, weight: .bold, design: .serif))
                .foregroundStyle(.white)
                .frame(width: 34, height: 34)
                .background(NomiTheme.accent, in: RoundedRectangle(cornerRadius: 9, style: .continuous))
                .accessibilityHidden(true)
            Text("Bienvenue dans Nomi")
                .font(.nomi(.largeTitle, weight: .bold))
                .tracking(-0.8)
                .foregroundStyle(NomiTheme.ink)
            Text("Un espace de commande personnel pour décider, agir et réviser — local d’abord, sans automatisation silencieuse.")
                .font(.nomi(.subheadline))
                .foregroundStyle(NomiTheme.ink2)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private var principles: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text("PRINCIPES")
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(NomiTheme.ink3)
                .padding(.horizontal, 1)
            VStack(spacing: 0) {
                onboardingRow(index: 0, icon: "command", title: "Commander", detail: "Créer, chercher ou demander depuis une seule entrée.")
                divider
                onboardingRow(index: 1, icon: "checklist", title: "Décider", detail: "Une prochaine action visible, pas un tableau décoratif.")
                divider
                onboardingRow(index: 2, icon: "timer", title: "Se concentrer", detail: "Minuteur explicite, pause contrôlée et notes lisibles.")
                divider
                onboardingRow(index: 3, icon: "lock.shield", title: "Rester local", detail: "Gemma 4 fonctionne sur appareil après téléchargement.")
            }
            .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
        }
    }

    private var divider: some View {
        Divider().overlay(NomiTheme.line.opacity(0.6)).padding(.leading, 42)
    }

    private var languagePanel: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("TRANSCRIPTION")
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(NomiTheme.ink3)
            Text("Langue de reconnaissance vocale")
                .font(.nomi(.subheadline, weight: .medium))
                .foregroundStyle(NomiTheme.ink)
            Picker("Langue de transcription", selection: $state.transcriptionLanguage) {
                Text("Français").tag("fr-FR")
                Text("English").tag("en-US")
            }
            .pickerStyle(.segmented)
            Text("L’interface complète reste francophone dans cette itération ; la langue concerne la reconnaissance vocale.")
                .font(.nomi(.caption))
                .foregroundStyle(NomiTheme.ink2)
                .fixedSize(horizontal: false, vertical: true)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(12)
        .background(NomiTheme.surface.opacity(0.72), in: RoundedRectangle(cornerRadius: 13, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 13, style: .continuous).stroke(NomiTheme.line.opacity(0.68), lineWidth: 0.7))
    }

    private func onboardingRow(index: Int, icon: String, title: String, detail: String) -> some View {
        HStack(alignment: .top, spacing: 9) {
            Image(systemName: icon)
                .font(.system(size: 12, weight: .medium))
                .foregroundStyle(index == 0 ? NomiTheme.accent : NomiTheme.ink2)
                .frame(width: 24, height: 24)
                .background((index == 0 ? NomiTheme.accentSoft : NomiTheme.surface2.opacity(0.55)), in: RoundedRectangle(cornerRadius: 7, style: .continuous))
            VStack(alignment: .leading, spacing: 2) {
                Text(title)
                    .font(.nomi(.subheadline, weight: .medium))
                    .foregroundStyle(NomiTheme.ink)
                Text(detail)
                    .font(.nomi(.caption))
                    .foregroundStyle(NomiTheme.ink2)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Spacer()
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 9)
    }
}

// MARK: — Barre latérale iPad (taille régulière uniquement — l'iPhone garde ses onglets)

/// Refonte iPad validée sur maquette : navigation aplatie avec raccourcis
/// clavier visibles, actions rapides, et le focus épinglé visible depuis
/// n'importe quel écran — les panneaux persistants plutôt que le modal,
/// comme le demande la HIG iPadOS.
struct IPadSidebar: View {
    @EnvironmentObject private var state: AppState
    @Binding var section: AppSection?
    @Binding var detailPath: NavigationPath

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text("n.")
                .font(.nomi(.title2, weight: .bold))
                .foregroundStyle(ClairiereTheme.ink)
                .padding(.horizontal, 12)
                .padding(.top, 10)
                .padding(.bottom, 12)

            ForEach(Array(AppSection.allCases.enumerated()), id: \.element) { index, item in
                sidebarRow(item, shortcut: index + 1)
            }

            Text("RACCOURCIS")
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(ClairiereTheme.ink3)
                .padding(.horizontal, 12)
                .padding(.top, 16)
                .padding(.bottom, 5)

            shortcutRow(title: "Nouvelle transcription", icon: "mic") {
                NotificationCenter.default.post(name: .nomiOpenTranscription, object: nil)
            }
            shortcutRow(title: "Focus rapide", icon: "bolt") {
                if state.focusSession == nil, let first = state.openTasks.sorted(by: { $0.priority > $1.priority }).first {
                    state.startFocus(objective: first.title)
                }
            }

            Spacer(minLength: 8)

            if let session = state.focusSession {
                focusPin(session)
                    .padding(.horizontal, 8)
                    .padding(.bottom, 6)
            }

            Button {
                section = .today
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.1) {
                    detailPath.append(NomiDetailDestination.settings)
                }
            } label: {
                HStack(spacing: 9) {
                    Circle()
                        .fill(ClairiereTheme.lumiere)
                        .frame(width: 25, height: 25)
                    Text("Réglages")
                        .font(.nomi(.footnote))
                        .foregroundStyle(ClairiereTheme.ink2)
                    Spacer()
                }
                .padding(.horizontal, 12)
                .padding(.vertical, 8)
            }
            .buttonStyle(.plain)
        }
        .padding(.horizontal, 6)
        .frame(maxHeight: .infinity, alignment: .top)
        .background(ClairiereTheme.canvas.opacity(0.6))
    }

    private func sidebarRow(_ item: AppSection, shortcut: Int) -> some View {
        let active = (section ?? .today) == item
        return Button {
            section = item
        } label: {
            HStack(spacing: 10) {
                Image(systemName: item.icon)
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundStyle(active ? ClairiereTheme.braise : ClairiereTheme.ink2)
                    .frame(width: 20)
                Text(item.title)
                    .font(.nomi(.subheadline, weight: active ? .semibold : .regular))
                    .foregroundStyle(active ? ClairiereTheme.ink : ClairiereTheme.ink2)
                Spacer()
                if item == .board && !state.openTasks.isEmpty {
                    Text("\(state.openTasks.count)")
                        .font(.nomi(.caption2, weight: .bold))
                        .foregroundStyle(.white)
                        .padding(.horizontal, 6)
                        .padding(.vertical, 2)
                        .background(ClairiereTheme.braise, in: Capsule())
                } else {
                    Text("⌘\(shortcut)")
                        .font(.nomi(.caption2))
                        .foregroundStyle(ClairiereTheme.ink3)
                        .padding(.horizontal, 5)
                        .padding(.vertical, 2)
                        .background(ClairiereTheme.surface.opacity(0.8), in: RoundedRectangle(cornerRadius: 5, style: .continuous))
                        .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).stroke(ClairiereTheme.line, lineWidth: 0.6))
                }
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 9)
            .background(active ? ClairiereTheme.surface : .clear, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
        }
        .buttonStyle(.plain)
        .keyboardShortcut(KeyEquivalent(Character("\(shortcut)")), modifiers: .command)
    }

    private func shortcutRow(title: String, icon: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 10) {
                Image(systemName: icon)
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundStyle(ClairiereTheme.ink3)
                    .frame(width: 20)
                Text(title)
                    .font(.nomi(.footnote))
                    .foregroundStyle(ClairiereTheme.ink2)
                Spacer()
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 8)
        }
        .buttonStyle(.plain)
    }

    /// Le focus épinglé — minuteur vivant, visible depuis tout écran de l'iPad.
    private func focusPin(_ session: FocusSession) -> some View {
        TimelineView(.periodic(from: .now, by: 1)) { context in
            VStack(alignment: .leading, spacing: 3) {
                Text("FOCUS EN COURS")
                    .font(.nomi(.caption2, weight: .bold))
                    .tracking(0.8)
                    .foregroundStyle(ClairiereTheme.mousse)
                Text(session.objective)
                    .font(.nomi(.footnote, weight: .semibold))
                    .foregroundStyle(ClairiereTheme.ink)
                    .lineLimit(1)
                Text(pinDuration(session, at: context.date))
                    .font(.nomi(.title3, weight: .bold))
                    .monospacedDigit()
                    .foregroundStyle(ClairiereTheme.mousse)
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 10)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(ClairiereTheme.mousseSoft, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
        }
    }

    private func pinDuration(_ session: FocusSession, at date: Date) -> String {
        let activePause = session.status == .paused ? date.timeIntervalSince(session.pausedAt ?? date) : 0
        let seconds = max(0, Int(date.timeIntervalSince(session.startedAt) - session.pausedSeconds - activePause))
        if seconds < 3600 { return String(format: "%02d:%02d", seconds / 60, seconds % 60) }
        return String(format: "%02d:%02d:%02d", seconds / 3600, seconds % 3600 / 60, seconds % 60)
    }
}
