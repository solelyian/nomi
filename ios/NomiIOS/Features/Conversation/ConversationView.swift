import SwiftUI
import UIKit
import NomiCore

struct ConversationView: View {
    @EnvironmentObject private var state: AppState
    @Environment(\.verticalSizeClass) private var verticalSizeClass
    @Environment(\.horizontalSizeClass) private var horizontalSizeClass
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var input = ""
    @State private var latestMessageVisible = true
    @State private var restoreBottomAfterKeyboard = false
    @State private var threadLibraryPresented = false
    @State private var threadSearch = ""

    private var canSend: Bool {
        !input.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty && !state.isGeneratingReply
    }

    private var contentWidth: CGFloat {
        horizontalSizeClass == .regular ? 680 : .infinity
    }

    var body: some View {
        ZStack(alignment: .leading) {
            conversationContent
                .disabled(threadLibraryPresented)
                .accessibilityHidden(threadLibraryPresented)

            if threadLibraryPresented {
                Color.black.opacity(0.24)
                    .ignoresSafeArea()
                    .contentShape(Rectangle())
                    .onTapGesture { closeThreadLibrary() }
                    .accessibilityHidden(true)
                    .transition(.opacity)
                    .zIndex(1)

                threadLibrary
                    .transition(reduceMotion ? .opacity : .move(edge: .leading).combined(with: .opacity))
                    .zIndex(2)
            }
        }
        .animation(reduceMotion ? nil : .easeOut(duration: 0.22), value: threadLibraryPresented)
        .nomiScreenBackground()
    }

    private var conversationContent: some View {
        Group {
            if horizontalSizeClass == .regular {
                // iPad : colonne de lecture resserrée + panneau de contexte
                // persistant à droite — la HIG demande de minimiser le modal
                // et d'élever le contenu. iPhone : strictement inchangé.
                HStack(spacing: 0) {
                    conversationColumn
                    contextPanel
                }
            } else {
                conversationColumn
            }
        }
    }

    private var conversationColumn: some View {
        VStack(spacing: 0) {
            topControls
            GeometryReader { geometry in
                ScrollViewReader { proxy in
                    ScrollView {
                        HStack(spacing: 0) {
                            Spacer(minLength: 0)
                            LazyVStack(alignment: .leading, spacing: 21) {
                                if !(state.activeThread?.messages.contains { $0.role == .user } ?? false) {
                                    emptyState
                                        .frame(maxWidth: .infinity)
                                        .frame(minHeight: max(340, geometry.size.height - 42))
                                } else {
                                    ForEach(state.activeThread?.messages ?? []) { message in
                                        bubble(message)
                                    }
                                }
                                Color.clear
                                    .frame(height: 1)
                                    .id("conversation-bottom")
                                    .onAppear { latestMessageVisible = true }
                                    .onDisappear { latestMessageVisible = false }
                            }
                            .frame(maxWidth: contentWidth, alignment: .leading)
                            Spacer(minLength: 0)
                        }
                        .padding(.horizontal, horizontalSizeClass == .regular ? 24 : 18)
                        .padding(.top, 8)
                        .padding(.bottom, verticalSizeClass == .compact ? 76 : 24)
                    }
                    .onChange(of: state.activeThread?.messages.count ?? 0) { _, _ in
                        withAnimation { proxy.scrollTo("conversation-bottom", anchor: .bottom) }
                    }
                    .onAppear {
                        if let threadID = state.activeThreadID {
                            input = state.conversationDrafts[threadID] ?? ""
                        }
                        DispatchQueue.main.async { proxy.scrollTo("conversation-bottom", anchor: .bottom) }
                    }
                    .onChange(of: state.activeThreadID) { oldID, newID in
                        if let oldID, oldID != newID {
                            state.conversationDrafts[oldID] = input
                        }
                        if let newID {
                            input = state.conversationDrafts[newID] ?? ""
                        }
                        DispatchQueue.main.async { proxy.scrollTo("conversation-bottom", anchor: .bottom) }
                    }
                    .onChange(of: state.activeThread?.messages.last?.text ?? "") { _, _ in
                        withAnimation(.linear(duration: 0.08)) { proxy.scrollTo("conversation-bottom", anchor: .bottom) }
                    }
                    .onReceive(NotificationCenter.default.publisher(for: UIResponder.keyboardWillShowNotification)) { _ in
                        restoreBottomAfterKeyboard = latestMessageVisible
                    }
                    .onReceive(NotificationCenter.default.publisher(for: UIResponder.keyboardDidShowNotification)) { _ in
                        guard restoreBottomAfterKeyboard else { return }
                        restoreBottomAfterKeyboard = false
                        DispatchQueue.main.async {
                            withAnimation(.easeOut(duration: 0.16)) { proxy.scrollTo("conversation-bottom", anchor: .bottom) }
                        }
                    }
                }
            }
            composer
        }
        .onDisappear {
            if let threadID = state.activeThreadID {
                state.conversationDrafts[threadID] = input
            }
        }
    }

    // MARK: — Panneau contexte iPad

    /// Ce que Nomi sait de la journée, le modèle actif, les derniers calculs
    /// vérifiés — tout réel, tiré de l'état, jamais inventé.
    private var contextPanel: some View {
        VStack(alignment: .leading, spacing: 12) {
            contextCard(title: "VOTRE JOURNÉE") {
                if let session = state.focusSession {
                    contextRow("● Focus : \(session.objective)")
                }
                contextRow("○ \(state.openTasks.count) tâche\(state.openTasks.count > 1 ? "s" : "") à faire")
                let late = state.openTasks.filter { task in
                    guard let due = task.dueDate else { return false }
                    return due < .now && !Calendar.current.isDateInToday(due)
                }.count
                if late > 0 {
                    contextRow("○ \(late) échéance\(late > 1 ? "s" : "") en retard")
                }
            }
            contextCard(title: "MODÈLE") {
                contextRow(state.gemmaManager.state(for: state.gemmaManager.selectedModel) == .downloaded ? "Gemma 4 — sur cet appareil" : "Gemma 4 non installé")
                HStack(spacing: 5) {
                    Image(systemName: "checkmark.circle.fill")
                        .font(.system(size: 10))
                        .foregroundStyle(NomiTheme.success)
                    Text("aucun envoi réseau")
                        .font(.nomi(.caption2))
                        .foregroundStyle(NomiTheme.success)
                }
            }
            let calcs = verifiedCalcs
            if !calcs.isEmpty {
                contextCard(title: "DERNIERS CALCULS") {
                    ForEach(calcs, id: \.self) { line in
                        contextRow(line + " ✓")
                    }
                }
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 14)
        .padding(.top, 14)
        .frame(width: 268)
        .frame(maxHeight: .infinity, alignment: .top)
    }

    private func contextCard<Content: View>(title: String, @ViewBuilder content: () -> Content) -> some View {
        VStack(alignment: .leading, spacing: 7) {
            Text(title)
                .font(.nomi(.caption2, weight: .bold))
                .tracking(0.8)
                .foregroundStyle(NomiTheme.ink3)
            content()
        }
        .padding(13)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(NomiTheme.surface.opacity(0.94), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.7), lineWidth: 0.7))
    }

    private func contextRow(_ text: String) -> some View {
        Text(text)
            .font(.nomi(.caption))
            .foregroundStyle(NomiTheme.ink2)
            .fixedSize(horizontal: false, vertical: true)
    }

    /// Les calculs vérifiés du fil actif — la preuve reste visible pendant
    /// l'échange, comme validé sur maquette.
    private var verifiedCalcs: [String] {
        (state.activeThread?.messages ?? [])
            .filter { $0.verification?.certificate != nil }
            .suffix(3)
            .compactMap { message in
                let text = message.text.replacingOccurrences(of: "\n", with: " ")
                return text.count > 40 ? String(text.prefix(40)) + "…" : text
            }
    }

    private var topControls: some View {
        HStack(spacing: 0) {
            Spacer(minLength: 0)
            HStack {
                topIconButton("line.3.horizontal", label: "Conversations récentes") {
                    withAnimation(reduceMotion ? nil : .easeOut(duration: 0.22)) {
                        threadLibraryPresented = true
                    }
                }
                Spacer()
                topIconButton("square.and.pencil", label: "Nouvelle conversation") {
                    state.newThread()
                }
            }
            .frame(maxWidth: contentWidth)
            Spacer(minLength: 0)
        }
        .padding(.horizontal, horizontalSizeClass == .regular ? 24 : 18)
        .padding(.top, verticalSizeClass == .compact ? 4 : 8)
        .padding(.bottom, verticalSizeClass == .compact ? 4 : 7)
    }

    private func topIconButton(_ systemName: String, label: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: systemName)
                .font(.nomi(.subheadline, weight: .semibold))
                .foregroundStyle(NomiTheme.ink)
                .frame(width: 39, height: 39)
                .contentShape(Circle())
                .nomiLiquidGlass(shape: .circle, tint: NomiTheme.surface, tintStrength: 0.04, interactive: true)
        }
        .buttonStyle(.plain)
        .accessibilityLabel(label)
    }

    @ViewBuilder
    private func bubble(_ message: ChatMessage) -> some View {
        if message.role == .user {
            HStack(alignment: .bottom, spacing: 6) {
                Spacer(minLength: horizontalSizeClass == .regular ? 150 : 56)
                Text(message.createdAt.formatted(date: .omitted, time: .shortened))
                    .font(.nomi(.caption2))
                    .foregroundStyle(NomiTheme.ink3)
                Text(message.text)
                    .font(.nomi(.body))
                    .foregroundStyle(NomiTheme.ink)
                    .textSelection(.enabled)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.horizontal, 13)
                    .padding(.vertical, 10)
                    .background(NomiTheme.surface2, in: RoundedRectangle(cornerRadius: 20, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 20, style: .continuous).stroke(NomiTheme.line.opacity(0.8), lineWidth: 0.8))
            }
            .frame(maxWidth: .infinity)
            .accessibilityElement(children: .combine)
            .accessibilityLabel("Vous")
            .accessibilityValue(message.text)
        } else {
            VStack(alignment: .leading, spacing: 8) {
                HStack(spacing: 8) {
                    NomiOrb(size: 22)
                    Text("Nomi")
                        .font(.nomi(.subheadline, weight: .bold))
                        .foregroundStyle(ClairiereTheme.ink)
                    Spacer(minLength: 0)
                    Text(message.createdAt.formatted(date: .omitted, time: .shortened) + " · sur cet appareil")
                        .font(.nomi(.caption))
                        .foregroundStyle(ClairiereTheme.ink3)
                }
                Text(markdownAttributed(message.text))
                    .font(.nomi(.body))
                    .foregroundStyle(NomiTheme.ink)
                    .textSelection(.enabled)
                    .fixedSize(horizontal: false, vertical: true)
                if let verification = message.verification {
                    CalcCertificateCard(verification: verification)
                }
            }
            .padding(16)
            .padding(.trailing, 4)
            .frame(maxWidth: .infinity, alignment: .leading)
            .clairiereCard()
            .padding(.trailing, horizontalSizeClass == .regular ? 72 : 8)
            // Avec un certificat pliable, la combinaison empêcherait VoiceOver
            // d'atteindre le contrôle — les enfants restent focusables séparément.
            .accessibilityElement(children: message.verification == nil ? .combine : .contain)
            .accessibilityLabel("Nomi")
            .accessibilityValue(message.verification == nil ? message.text : "")
        }
    }

    private var emptyState: some View {
        VStack(spacing: 14) {
            NomiOrb(size: 54)
            Text("Bonjour.")
                .font(.nomi(.title, weight: .bold))
                .tracking(-0.5)
                .multilineTextAlignment(.center)
                .foregroundStyle(NomiTheme.ink)
            NavigationLink(value: NomiDetailDestination.gemma) {
                HStack(spacing: 6) {
                    Circle()
                        .fill(state.gemmaManager.selectedModelURL == nil ? NomiTheme.warning : NomiTheme.success)
                        .frame(width: 5, height: 5)
                    Text(state.gemmaManager.selectedModelURL == nil ? "Gemma 4 · à installer" : "Gemma 4 · local prêt")
                        .font(.nomi(.caption, weight: .semibold))
                    Image(systemName: "chevron.right")
                        .font(.system(size: 8, weight: .bold))
                }
                .foregroundStyle(NomiTheme.ink2)
                .padding(.horizontal, 12)
                .padding(.vertical, 8)
                .background(NomiTheme.surface2.opacity(0.52), in: Capsule())
                .overlay(Capsule().stroke(NomiTheme.line.opacity(0.55), lineWidth: 0.7))
            }
            .buttonStyle(.plain)
            .accessibilityLabel("État Gemma 4 et réglages")
        }
        .padding(.horizontal, 20)
    }

    private func markdownAttributed(_ text: String) -> AttributedString {
        (try? AttributedString(markdown: text, options: .init(interpretedSyntax: .inlineOnlyPreservingWhitespace))) ?? AttributedString(text)
    }

    private var composer: some View {
        HStack(spacing: 0) {
            Spacer(minLength: 0)
            VStack(alignment: .leading, spacing: 7) {
                TextField("Demander à Nomi…", text: $input, axis: .vertical)
                    .textFieldStyle(.plain)
                    .font(.nomi(.callout))
                    .foregroundStyle(NomiTheme.ink)
                    .lineLimit(1...5)
                    .padding(.horizontal, 12)
                    .padding(.top, 9)
                HStack(spacing: 9) {
                    promptMenu
                    gemmaLink
                    Spacer(minLength: 4)
                    sendButton
                }
                .padding(.horizontal, 8)
                .padding(.bottom, 2)
                .padding(.bottom, 8)
            }
            .frame(maxWidth: contentWidth)
            .background(NomiTheme.surface.opacity(0.94), in: RoundedRectangle(cornerRadius: 21, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 21, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.8))
            .shadow(color: NomiTheme.ink.opacity(0.055), radius: 14, y: 6)
            Spacer(minLength: 0)
        }
        .padding(.horizontal, horizontalSizeClass == .regular ? 24 : 14)
        .padding(.top, verticalSizeClass == .compact ? 5 : 8)
        .padding(.bottom, verticalSizeClass == .compact ? 4 : 8)
    }

    private var promptMenu: some View {
        Menu {
            Button("Planifier ma soirée") { insertPrompt("Planifier ma soirée") }
            Button("Créer une fiche") { insertPrompt("Créer une fiche") }
            Button("Vérifier un calcul") { insertPrompt("Vérifier un calcul") }
        } label: {
            Image(systemName: "plus")
                .font(.nomi(.subheadline, weight: .bold))
                .foregroundStyle(NomiTheme.ink)
                .frame(width: 34, height: 34)
                .background(NomiTheme.surface2.opacity(0.72), in: Circle())
        }
        .accessibilityLabel("Points de départ")
    }

    private var gemmaLink: some View {
        NavigationLink(value: NomiDetailDestination.gemma) {
            HStack(spacing: 5) {
                Circle()
                    .fill(state.gemmaManager.selectedModelURL == nil ? NomiTheme.warning : NomiTheme.success)
                    .frame(width: 5, height: 5)
                Text(state.gemmaManager.selectedModelURL == nil ? "Gemma 4 · à installer" : "Gemma 4 · local")
                    .font(.nomi(.caption, weight: .semibold))
                    .lineLimit(1)
            }
            .foregroundStyle(NomiTheme.ink2)
            .padding(.horizontal, 10)
            .padding(.vertical, 8)
            .background(NomiTheme.surface2.opacity(0.52), in: Capsule())
        }
        .buttonStyle(.plain)
        .accessibilityLabel("Réglages Gemma 4")
    }

    private var sendButton: some View {
        Button {
            state.sendMessage(input)
            if let threadID = state.activeThreadID {
                state.conversationDrafts.removeValue(forKey: threadID)
            }
            input = ""
        } label: {
            Image(systemName: "arrow.up")
                .font(.nomi(.headline, weight: .bold))
                .foregroundStyle(canSend ? .white : NomiTheme.ink3)
                .frame(width: 36, height: 36)
                .background(canSend ? NomiTheme.accent : NomiTheme.surface2.opacity(0.68), in: Circle())
                .overlay(Circle().stroke(NomiTheme.line.opacity(canSend ? 0 : 0.65), lineWidth: 0.8))
        }
        .buttonStyle(.plain)
        .disabled(!canSend)
        .accessibilityLabel("Envoyer")
    }

    private func insertPrompt(_ prompt: String) {
        let trimmed = input.trimmingCharacters(in: .whitespacesAndNewlines)
        input = trimmed.isEmpty ? prompt : trimmed + " " + prompt
    }

    private var filteredThreads: [ChatThread] {
        let query = threadSearch.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !query.isEmpty else { return state.threads }
        return state.threads.filter { thread in
            thread.title.lowercased().contains(query) || thread.messages.contains { $0.text.lowercased().contains(query) }
        }
    }

    private var threadLibrary: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack {
                Text("Nomi")
                    .font(.nomi(.title2, weight: .bold))
                    .foregroundStyle(NomiTheme.ink)
                Spacer()
                Button {
                    closeThreadLibrary()
                } label: {
                    Image(systemName: "xmark")
                        .font(.nomi(.caption, weight: .bold))
                        .foregroundStyle(NomiTheme.ink2)
                        .frame(width: 32, height: 32)
                        .background(NomiTheme.surface2.opacity(0.56), in: Circle())
                }
                .buttonStyle(.plain)
                .accessibilityLabel("Fermer les conversations")
            }
            .padding(.horizontal, 18)
            .padding(.top, 14)
            .padding(.bottom, 13)

            HStack(spacing: 7) {
                Image(systemName: "magnifyingglass")
                    .font(.nomi(.caption, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink3)
                TextField("Rechercher", text: $threadSearch)
                    .textFieldStyle(.plain)
                    .font(.nomi(.subheadline))
                    .foregroundStyle(NomiTheme.ink)
            }
            .padding(.horizontal, 11)
            .padding(.vertical, 9)
            .background(NomiTheme.surface.opacity(0.72), in: RoundedRectangle(cornerRadius: 11, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 11, style: .continuous).stroke(NomiTheme.line.opacity(0.62), lineWidth: 0.7))
            .padding(.horizontal, 16)
            .padding(.bottom, 13)

            Text("RÉCENTS")
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.0)
                .foregroundStyle(NomiTheme.ink3)
                .padding(.horizontal, 19)
                .padding(.bottom, 6)

            ScrollView {
                LazyVStack(spacing: 2) {
                    ForEach(filteredThreads) { thread in
                        threadRow(thread)
                    }
                    if filteredThreads.isEmpty {
                        Text("Aucune conversation ne correspond à cette recherche.")
                            .font(.nomi(.caption))
                            .foregroundStyle(NomiTheme.ink2)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .padding(.horizontal, 19)
                            .padding(.top, 10)
                    }
                }
                .padding(.horizontal, 8)
            }

            Button {
                state.newThread()
                closeThreadLibrary()
            } label: {
                Label("Nouvelle conversation", systemImage: "plus")
                    .frame(maxWidth: .infinity)
            }
            .buttonStyle(.nomiPrimary)
            .padding(.horizontal, 16)
            .padding(.top, 8)
            .padding(.bottom, 14)
        }
        .frame(width: 318)
        .frame(maxHeight: .infinity)
        .background(NomiTheme.canvas.ignoresSafeArea())
        .overlay(alignment: .trailing) {
            Rectangle()
                .fill(NomiTheme.line.opacity(0.7))
                .frame(width: 0.7)
                .ignoresSafeArea()
        }
    }

    private func threadRow(_ thread: ChatThread) -> some View {
        let selected = thread.id == state.activeThreadID
        return Button {
            state.activeThreadID = thread.id
            closeThreadLibrary()
        } label: {
            HStack(alignment: .center, spacing: 9) {
                Image(systemName: "bubble.left")
                    .font(.nomi(.subheadline))
                    .foregroundStyle(selected ? NomiTheme.accent : NomiTheme.ink3)
                    .frame(width: 20)
                VStack(alignment: .leading, spacing: 2) {
                    Text(thread.title)
                        .font(.nomi(.subheadline, weight: selected ? .bold : .regular))
                        .foregroundStyle(NomiTheme.ink)
                        .lineLimit(1)
                    if let preview = thread.messages.last?.text, !preview.isEmpty {
                        Text(preview)
                            .font(.nomi(.caption))
                            .foregroundStyle(NomiTheme.ink2)
                            .lineLimit(1)
                    }
                }
                Spacer(minLength: 5)
                if selected {
                    Image(systemName: "checkmark")
                        .font(.system(size: 10, weight: .bold))
                        .foregroundStyle(NomiTheme.accent)
                }
            }
            .padding(.horizontal, 10)
            .padding(.vertical, 9)
            .background(selected ? NomiTheme.accentSoft.opacity(0.56) : Color.clear, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
            .contentShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
        }
        .buttonStyle(.plain)
    }

    private func closeThreadLibrary() {
        withAnimation(reduceMotion ? nil : .easeOut(duration: 0.20)) {
            threadLibraryPresented = false
        }
    }
}


/// Certificat de calcul — carte pliable, signature du langage :
/// mousse pour le vérifié, ambre pour l'interprété, lignes mono, jamais imitable par du texte.
private struct CalcCertificateCard: View {
    let verification: CalculationVerification
    @State private var expanded = false

    private var isVerified: Bool { verification.status == .verified }

    private var title: String {
        switch verification.status {
        case .verified:
            // Le mode de preuve dépend de la voie : recoupement noyau/vérificateur
            // (« agree ») pour les expressions directes, inversion exacte et invariants
            // (« inverse ») pour les schémas du catalogue — jamais la même affirmation.
            if let verifier = decodedCertificate?.verifier {
                return verifier == "inverse" ? "Vérifié par le calcul inverse" : "Vérifié par deux calculs indépendants"
            }
            return "Vérifié — calcul exact"
        case .interpreted: return "Interprété — exact, mais à contrôler"
        case .mismatch: return "Désaccord entre les moteurs"
        case .unsupported: return "Calcul non vérifié"
        case .invalid: return "Expression invalide"
        }
    }

    private var tint: Color { isVerified ? ClairiereTheme.mousse : ClairiereTheme.ambre }
    private var tintSoft: Color { isVerified ? ClairiereTheme.mousseSoft : ClairiereTheme.ambreSoft }

    private struct CertificatePayload: Decodable {
        struct Step: Decodable {
            let id: String
            let expression: String
            let value: String
            let unit: String
        }
        let steps: [Step]
        let verifier: String
        let grounding: String
    }

    private var decodedCertificate: CertificatePayload? {
        guard let certificate = verification.certificate, !certificate.isEmpty,
              let data = certificate.data(using: .utf8) else { return nil }
        return try? JSONDecoder().decode(CertificatePayload.self, from: data)
    }

    var body: some View {
        VStack(spacing: 0) {
            Button {
                withAnimation(.spring(response: 0.3, dampingFraction: 0.8)) { expanded.toggle() }
            } label: {
                HStack(spacing: 8) {
                    ZStack {
                        Circle().fill(tint).frame(width: 16, height: 16)
                        Image(systemName: isVerified ? "checkmark" : "diamond")
                            .font(.system(size: 8, weight: .black))
                            .foregroundStyle(.white)
                    }
                    Text(title)
                        .font(.nomi(.footnote, weight: .bold))
                        .foregroundStyle(tint)
                        .lineLimit(2)
                        .fixedSize(horizontal: false, vertical: true)
                    Spacer(minLength: 4)
                    Image(systemName: expanded ? "chevron.up" : "chevron.down")
                        .font(.system(size: 10, weight: .bold))
                        .foregroundStyle(tint.opacity(0.7))
                }
                .padding(.horizontal, 14)
                .padding(.vertical, 11)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .accessibilityLabel(title)
            .accessibilityHint(expanded ? "Replier le détail du calcul" : "Déplier le détail du calcul")

            if expanded {
                VStack(alignment: .leading, spacing: 0) {
                    if let certificate = decodedCertificate, !certificate.steps.isEmpty {
                        VStack(alignment: .leading, spacing: 6) {
                            // Schéma du catalogue : toutes les étapes portent le nom du
                            // schéma comme expression — l'identifiant de sortie est le nom
                            // parlant (« remise », « prix final »). Expression directe :
                            // une seule étape, l'expression est le calcul lui-même.
                            // Seule la voie catalogue (« inverse ») nomme ses étapes par
                            // sortie — les certificats interprétés portent de vraies
                            // formules dans expression, même ancrées.
                            let schemaMode = certificate.verifier == "inverse"
                            ForEach(Array(certificate.steps.enumerated()), id: \.offset) { _, step in
                                HStack(alignment: .firstTextBaseline) {
                                    // Multi-étapes hors catalogue : une formule peut référencer
                                    // une étape précédente par son identifiant — il doit rester
                                    // visible pour que la référence soit définie dans le certificat.
                                    let label = schemaMode
                                        ? step.id.replacingOccurrences(of: "_", with: " ")
                                        : (certificate.steps.count > 1 ? "\(step.id) · \(step.expression)" : step.expression)
                                    Text(label)
                                        .font(.nomi(.footnote).monospaced())
                                        .foregroundStyle(ClairiereTheme.ink2)
                                        .fixedSize(horizontal: false, vertical: true)
                                    Spacer(minLength: 8)
                                    Text("\(step.value.hasPrefix("≈") ? "" : "= ")\(step.value)\(step.unit.isEmpty ? "" : " " + step.unit)")
                                        .font(.nomi(.footnote, weight: .bold).monospaced())
                                        .foregroundStyle(ClairiereTheme.ink)
                                }
                            }
                            Text(certificate.verifier == "agree" ? "recalculé par un second moteur indépendant — même résultat" : "calcul inverse exact · propriétés du calcul respectées")
                                .font(.nomi(.caption))
                                .foregroundStyle(ClairiereTheme.ink3)
                                .padding(.top, 2)
                        }
                        .padding(.horizontal, 14)
                        .padding(.vertical, 10)
                        .frame(maxWidth: .infinity, alignment: .leading)
                    } else if !verification.expression.isEmpty {
                        Text(verification.expression)
                            .font(.nomi(.footnote).monospaced())
                            .foregroundStyle(ClairiereTheme.ink2)
                            .fixedSize(horizontal: false, vertical: true)
                            .padding(.horizontal, 14)
                            .padding(.vertical, 10)
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                    if !verification.message.isEmpty {
                        Text(verification.message)
                            .font(.nomi(.caption).monospaced())
                            .foregroundStyle(ClairiereTheme.ink3)
                            .fixedSize(horizontal: false, vertical: true)
                            .padding(.horizontal, 14)
                            .padding(.vertical, 8)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .overlay(alignment: .top) {
                                Rectangle().fill(ClairiereTheme.line).frame(height: 1)
                            }
                    }
                }
                .transition(.opacity.combined(with: .move(edge: .top)))
            }
        }
        .background(tintSoft.opacity(0.5), in: RoundedRectangle(cornerRadius: ClairiereTheme.innerRadius, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: ClairiereTheme.innerRadius, style: .continuous).strokeBorder(ClairiereTheme.line, lineWidth: 1))
    }
}
