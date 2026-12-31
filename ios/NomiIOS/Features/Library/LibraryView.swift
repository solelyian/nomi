import SwiftUI
import NomiCore

struct LibraryView: View {
    @EnvironmentObject private var state: AppState
    @State private var selectedSheet: RevisionSheet?
    @State private var selectedTranscript: CourseTranscript?
    @State private var creatingSheet = false

    @Environment(\.horizontalSizeClass) private var horizontalSizeClass
    @State private var detailItem: LibraryDetailItem?
    @State private var searchText = ""

    /// Élément affiché dans le panneau de détail du mode maître-détail iPad.
    private enum LibraryDetailItem: Identifiable, Hashable {
        case transcript(CourseTranscript)
        case sheet(RevisionSheet)

        var id: UUID {
            switch self {
            case .transcript(let t): t.id
            case .sheet(let s): s.id
            }
        }

        static func == (lhs: LibraryDetailItem, rhs: LibraryDetailItem) -> Bool {
            lhs.id == rhs.id
        }

        func hash(into hasher: inout Hasher) {
            hasher.combine(id)
        }
    }

    var body: some View {
        Group {
            if horizontalSizeClass == .regular {
                masterDetailBody
            } else {
                listBody
            }
        }
        .nomiScreenBackground()
        .navigationTitle("")
        .sheet(isPresented: $creatingSheet) { NewRevisionSourceView() }
        .sheet(item: $selectedSheet) { sheet in
            NavigationStack { StoredSheetDetail(sheet: sheet) }
                .modifier(NomiPageSheetSizing())
        }
        .sheet(item: $selectedTranscript) { transcript in
            NavigationStack { TranscriptDetailView(transcript: transcript) }
                .modifier(NomiPageSheetSizing())
        }
    }

    /// iPhone (compact) : la liste unique historique, strictement inchangée.
    private var listBody: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                header
                captureActions
                transcriptsList
                sheetsList
                honestyPanel
            }
            .padding(.horizontal, 18)
            .padding(.top, 14)
            .nomiBottomContentInset()
        }
    }

    // MARK: — Maître-détail iPad

    /// Navigation aplatie façon Mail/Notes : la liste à gauche, le contenu
    /// à droite, sans aucun aller-retour. Validé sur maquette.
    private var masterDetailBody: some View {
        HStack(spacing: 0) {
            VStack(alignment: .leading, spacing: 10) {
                HStack(spacing: 7) {
                    Image(systemName: "magnifyingglass")
                        .font(.system(size: 12, weight: .semibold))
                        .foregroundStyle(NomiTheme.ink3)
                    TextField("Rechercher…", text: $searchText)
                        .textFieldStyle(.plain)
                        .font(.nomi(.footnote))
                }
                .padding(.horizontal, 11)
                .padding(.vertical, 8)
                .background(NomiTheme.surface, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).stroke(NomiTheme.line.opacity(0.8), lineWidth: 0.7))

                captureActionsCompact

                ScrollView {
                    VStack(alignment: .leading, spacing: 4) {
                        detailSectionLabel("TRANSCRIPTIONS", count: filteredTranscripts.count)
                        ForEach(filteredTranscripts) { transcript in
                            detailRowButton(
                                title: transcript.title,
                                subtitle: "\(transcript.segments.count) segments · \(transcript.createdAt.formatted(date: .abbreviated, time: .omitted))",
                                icon: "waveform.and.mic",
                                item: .transcript(transcript)
                            )
                        }
                        if filteredTranscripts.isEmpty {
                            Text("Aucune transcription.")
                                .font(.nomi(.caption))
                                .foregroundStyle(NomiTheme.ink3)
                                .padding(.leading, 8)
                        }
                        detailSectionLabel("SUPPORTS", count: filteredSheets.count)
                            .padding(.top, 8)
                        ForEach(filteredSheets) { sheet in
                            detailRowButton(
                                title: sheet.title,
                                subtitle: "\(sheet.format.frenchTitle) · \(sheet.createdAt.formatted(date: .abbreviated, time: .omitted))",
                                icon: "rectangle.on.rectangle",
                                item: .sheet(sheet)
                            )
                        }
                        if filteredSheets.isEmpty {
                            Text("Aucune fiche.")
                                .font(.nomi(.caption))
                                .foregroundStyle(NomiTheme.ink3)
                                .padding(.leading, 8)
                        }
                    }
                }
                .scrollIndicators(.hidden)
            }
            .padding(12)
            .frame(width: 320)
            .frame(maxHeight: .infinity)
            .background(NomiTheme.surface2.opacity(0.45))

            Rectangle().fill(NomiTheme.line.opacity(0.7)).frame(width: 1)

            Group {
                if let item = detailItem {
                    switch item {
                    case .transcript(let transcript):
                        TranscriptDetailView(transcript: transcript)
                    case .sheet(let sheet):
                        StoredSheetDetail(sheet: sheet)
                    }
                } else {
                    VStack(spacing: 10) {
                        Image(systemName: "rectangle.stack")
                            .font(.system(size: 26, weight: .light))
                            .foregroundStyle(NomiTheme.ink3)
                        Text("Sélectionnez un élément — il s'affiche ici, sans quitter l'écran.")
                            .font(.nomi(.footnote))
                            .foregroundStyle(NomiTheme.ink3)
                            .multilineTextAlignment(.center)
                            .frame(maxWidth: 300)
                    }
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .padding(.top, 4)
        .onAppear {
            if detailItem == nil {
                if let first = state.transcripts.first {
                    detailItem = .transcript(first)
                } else if let first = state.revisionSheets.first {
                    detailItem = .sheet(first)
                }
            }
        }
    }

    private var filteredTranscripts: [CourseTranscript] {
        let query = searchText.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !query.isEmpty else { return state.transcripts }
        return state.transcripts.filter { $0.title.lowercased().contains(query) }
    }

    private var filteredSheets: [RevisionSheet] {
        let query = searchText.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !query.isEmpty else { return state.revisionSheets }
        return state.revisionSheets.filter { $0.title.lowercased().contains(query) }
    }

    private func detailSectionLabel(_ title: String, count: Int) -> some View {
        HStack(alignment: .firstTextBaseline) {
            Text(title)
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(NomiTheme.ink3)
            Spacer()
            Text("\(count)")
                .font(.caption2.monospaced())
                .foregroundStyle(NomiTheme.ink3)
        }
        .padding(.horizontal, 4)
    }

    private func detailRowButton(title: String, subtitle: String, icon: String, item: LibraryDetailItem) -> some View {
        let selected = detailItem == item
        return Button {
            detailItem = item
        } label: {
            HStack(spacing: 9) {
                Image(systemName: icon)
                    .font(.system(size: 11, weight: .medium))
                    .foregroundStyle(NomiTheme.accent)
                    .frame(width: 24, height: 24)
                    .background(NomiTheme.accentSoft, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
                VStack(alignment: .leading, spacing: 2) {
                    Text(title)
                        .font(.nomi(.footnote, weight: selected ? .bold : .medium))
                        .foregroundStyle(NomiTheme.ink)
                        .lineLimit(1)
                    Text(subtitle)
                        .font(.nomi(.caption2))
                        .foregroundStyle(NomiTheme.ink3)
                        .lineLimit(1)
                }
                Spacer(minLength: 6)
            }
            .padding(.horizontal, 8)
            .padding(.vertical, 8)
            .background(selected ? NomiTheme.surface : .clear, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
            .overlay(selected ? RoundedRectangle(cornerRadius: 10, style: .continuous).stroke(NomiTheme.line.opacity(0.9), lineWidth: 0.8) : nil)
        }
        .buttonStyle(.plain)
    }

    private var captureActionsCompact: some View {
        HStack(spacing: 8) {
            NavigationLink(value: NomiDetailDestination.transcript) {
                Label("Transcrire", systemImage: "waveform.and.mic")
                    .font(.nomi(.caption, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink)
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 8)
            }
            .buttonStyle(.plain)
            .background(NomiTheme.surface, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).stroke(NomiTheme.line.opacity(0.8), lineWidth: 0.7))
            Button { creatingSheet = true } label: {
                Label("Nouvelle fiche", systemImage: "doc.text.magnifyingglass")
                    .font(.nomi(.caption, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink)
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 8)
            }
            .buttonStyle(.plain)
            .background(NomiTheme.surface, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 10, style: .continuous).stroke(NomiTheme.line.opacity(0.8), lineWidth: 0.7))
        }
    }

    private var header: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(alignment: .center) {
                VStack(alignment: .leading, spacing: 4) {
                    Text("Bibliothèque")
                        .font(.nomi(.largeTitle, weight: .bold))
                        .tracking(-0.7)
                        .foregroundStyle(NomiTheme.ink)
                    Text("Tout ce que vous gardez — à réviser et à retrouver")
                        .font(.nomi(.caption))
                        .foregroundStyle(NomiTheme.ink2)
                }
                Spacer()
                NavigationLink(value: NomiDetailDestination.settings) {
                    Image(systemName: "gearshape")
                        .font(.system(size: 14, weight: .semibold))
                        .foregroundStyle(NomiTheme.ink2)
                        .frame(width: 34, height: 34)
                        .background(NomiTheme.surface.opacity(0.9), in: Circle())
                        .overlay(Circle().stroke(NomiTheme.line, lineWidth: 0.8))
                }
                .buttonStyle(.plain)
                .accessibilityLabel("Réglages")
            }
        }
    }

    private var captureActions: some View {
        HStack(spacing: 10) {
            NavigationLink(value: NomiDetailDestination.transcript) {
                HStack(spacing: 8) {
                    Image(systemName: "waveform.and.mic")
                        .font(.system(size: 12, weight: .medium))
                        .foregroundStyle(NomiTheme.accent)
                    VStack(alignment: .leading, spacing: 1) {
                        Text("Transcrire")
                            .font(.nomi(.subheadline, weight: .semibold))
                            .foregroundStyle(NomiTheme.ink)
                        Text("Cours ou réunion")
                            .font(.nomi(.caption2))
                            .foregroundStyle(NomiTheme.ink3)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(11)
            }
            .buttonStyle(.plain)
            .background(NomiTheme.surface.opacity(0.94), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.8))
            Button { creatingSheet = true } label: {
                HStack(spacing: 8) {
                    Image(systemName: "doc.text.magnifyingglass")
                        .font(.system(size: 12, weight: .medium))
                        .foregroundStyle(NomiTheme.accent)
                    VStack(alignment: .leading, spacing: 1) {
                        Text("Nouvelle fiche")
                            .font(.nomi(.subheadline, weight: .semibold))
                            .foregroundStyle(NomiTheme.ink)
                        Text("Texte de cours")
                            .font(.nomi(.caption2))
                            .foregroundStyle(NomiTheme.ink3)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(11)
            }
            .buttonStyle(.plain)
            .background(NomiTheme.surface.opacity(0.94), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.8))
        }
    }

    private var transcriptsList: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .firstTextBaseline) {
                Text("TRANSCRIPTIONS")
                    .font(.nomi(.caption2, weight: .bold))
                    .tracking(1.1)
                    .foregroundStyle(NomiTheme.ink3)
                Spacer()
                Text("\(state.transcripts.count)")
                    .font(.caption2.monospaced())
                    .foregroundStyle(NomiTheme.ink3)
            }
            .padding(.horizontal, 1)
            VStack(spacing: 0) {
                ForEach(Array(state.transcripts.enumerated()), id: \.element.id) { index, transcript in
                    if index > 0 { Divider().overlay(NomiTheme.line.opacity(0.6)).padding(.leading, 42) }
                    Button { selectedTranscript = transcript } label: { transcriptRow(transcript) }
                    .buttonStyle(.plain)
                    .contextMenu {
                        Button("Supprimer", systemImage: "trash", role: .destructive) {
                            state.transcripts.removeAll { $0.id == transcript.id }
                        }
                    }
                }
                if state.transcripts.isEmpty {
                    Text("Aucune transcription pour l'instant. Touchez « Transcrire » pour enregistrer un cours — il restera ici.")
                        .font(.nomi(.caption))
                        .foregroundStyle(NomiTheme.ink3)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .padding(12)
                }
            }
            .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
        }
    }

    private func transcriptRow(_ transcript: CourseTranscript) -> some View {
        HStack(spacing: 9) {
            Image(systemName: "waveform.and.mic")
                .font(.system(size: 12, weight: .medium))
                .foregroundStyle(NomiTheme.accent)
                .frame(width: 24, height: 24)
                .background(NomiTheme.accentSoft, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
            VStack(alignment: .leading, spacing: 2) {
                HStack(spacing: 5) {
                    Text(transcript.title)
                        .font(.nomi(.subheadline, weight: .medium))
                        .foregroundStyle(NomiTheme.ink)
                        .lineLimit(1)
                    if transcript.isDemo {
                        Text("démonstration")
                            .font(.nomi(.caption2))
                            .foregroundStyle(NomiTheme.ink3)
                            .padding(.horizontal, 5)
                            .padding(.vertical, 1)
                            .background(NomiTheme.line.opacity(0.35), in: Capsule())
                    }
                }
                Text("\(transcript.segments.count) segments · \(transcript.createdAt.formatted(date: .abbreviated, time: .shortened))")
                    .font(.nomi(.caption2))
                    .foregroundStyle(NomiTheme.ink3)
                    .lineLimit(1)
            }
            Spacer(minLength: 8)
            Image(systemName: "chevron.right")
                .font(.system(size: 10, weight: .semibold))
                .foregroundStyle(NomiTheme.ink3)
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 9)
    }

    private var sheetsList: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .firstTextBaseline) {
                Text("SUPPORTS")
                    .font(.nomi(.caption2, weight: .bold))
                    .tracking(1.1)
                    .foregroundStyle(NomiTheme.ink3)
                Spacer()
                Text("\(state.revisionSheets.count)")
                    .font(.caption2.monospaced())
                    .foregroundStyle(NomiTheme.ink3)
            }
            .padding(.horizontal, 1)
            VStack(spacing: 0) {
                ForEach(Array(state.revisionSheets.enumerated()), id: \.element.id) { index, sheet in
                    if index > 0 { Divider().overlay(NomiTheme.line.opacity(0.6)).padding(.leading, 42) }
                    Button { selectedSheet = sheet } label: { sheetRow(sheet) }
                    .buttonStyle(.plain)
                    .contextMenu {
                        Button("Supprimer", systemImage: "trash", role: .destructive) {
                            state.revisionSheets.removeAll { $0.id == sheet.id }
                        }
                    }
                    .accessibilityAction(named: "Supprimer") {
                        state.revisionSheets.removeAll { $0.id == sheet.id }
                    }
                }
                if state.revisionSheets.isEmpty {
                    Text("Aucune fiche pour l'instant. Collez un texte de cours ou partez d'une transcription pour créer la première.")
                        .font(.nomi(.caption))
                        .foregroundStyle(NomiTheme.ink3)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .padding(12)
                }
            }
            .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
        }
    }

    private func sheetRow(_ sheet: RevisionSheet) -> some View {
        HStack(spacing: 9) {
            Image(systemName: "rectangle.on.rectangle")
                .font(.system(size: 12, weight: .medium))
                .foregroundStyle(NomiTheme.accent)
                .frame(width: 24, height: 24)
                .background(NomiTheme.accentSoft, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
            VStack(alignment: .leading, spacing: 2) {
                Text(sheet.title)
                    .font(.nomi(.subheadline, weight: .medium))
                    .foregroundStyle(NomiTheme.ink)
                    .lineLimit(1)
                Text("\(sheet.format.frenchTitle) · \(sheet.level.frenchTitle) · \(sheet.createdAt.formatted(date: .abbreviated, time: .omitted))")
                    .font(.nomi(.caption2))
                    .foregroundStyle(NomiTheme.ink3)
                    .lineLimit(1)
            }
            Spacer(minLength: 8)
            Image(systemName: "chevron.right")
                .font(.system(size: 10, weight: .semibold))
                .foregroundStyle(NomiTheme.ink3)
        }
        .padding(.horizontal, 10)
        .frame(minHeight: 48)
    }

    private var honestyPanel: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text("GÉNÉRATION DES FICHES")
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(NomiTheme.ink3)
            Label(state.gemmaManager.state(for: state.gemmaManager.selectedModel) == .downloaded ? "Gemma 4 actif — fiches générées sur cet appareil" : "Sans Gemma 4, fiches simplifiées extraites du texte — toujours hors ligne", systemImage: state.gemmaManager.state(for: state.gemmaManager.selectedModel) == .downloaded ? "checkmark.circle" : "info.circle")
                .font(.nomi(.caption))
                .foregroundStyle(state.gemmaManager.state(for: state.gemmaManager.selectedModel) == .downloaded ? NomiTheme.success : NomiTheme.ink2)
            Label("Flashcards et quiz consultables hors ligne", systemImage: "checkmark.circle")
                .font(.nomi(.caption))
                .foregroundStyle(NomiTheme.ink2)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(12)
        .background(NomiTheme.surface.opacity(0.72), in: RoundedRectangle(cornerRadius: 13, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 13, style: .continuous).stroke(NomiTheme.line.opacity(0.68), lineWidth: 0.7))
    }
}

private struct NewRevisionSourceView: View {
    @Environment(\.dismiss) private var dismiss
    @State private var sourceTitle = ""
    @State private var sourceText = ""

    private var canContinue: Bool {
        !sourceTitle.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty &&
        sourceText.trimmingCharacters(in: .whitespacesAndNewlines).count >= 80
    }

    var body: some View {
        NavigationStack {
            Form {
                Section("Source") {
                    TextField("Titre du cours ou document", text: $sourceTitle)
                    TextEditor(text: $sourceText)
                        .frame(minHeight: 220)
                        .accessibilityLabel("Texte source")
                }
                Section {
                    NavigationLink {
                        RevisionSheetView(
                            sourceText: sourceText.trimmingCharacters(in: .whitespacesAndNewlines),
                            sourceTitle: sourceTitle.trimmingCharacters(in: .whitespacesAndNewlines)
                        )
                    } label: {
                        Label("Préparer la fiche", systemImage: "sparkles")
                    }
                    .disabled(!canContinue)
                    Text("Collez au moins 80 caractères. Avec Gemma 4 installé, la fiche est générée sur cet appareil ; sinon une version simple est extraite du texte.")
                        .font(.nomi(.caption))
                        .foregroundStyle(.secondary)
                }
            }
            .navigationTitle("Nouvelle fiche")
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Fermer") { dismiss() }
                }
            }
        }
    }
}

struct StoredSheetDetail: View {
    var sheet: RevisionSheet

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                header
                sections
                if !sheet.flashcards.isEmpty { flashcards }
                if !sheet.quiz.isEmpty { quiz }
            }
            .padding(.horizontal, 18)
            .padding(.top, 14)
            .nomiBottomContentInset()
        }
        .nomiScreenBackground()
        .nomiChildNavigation()
        .navigationTitle("")
        .navigationBarTitleDisplayMode(.inline)
    }

    private var header: some View {
        VStack(alignment: .leading, spacing: 5) {
            Text(sheet.title)
                .font(.nomi(.title, weight: .bold))
                .tracking(-0.6)
                .foregroundStyle(NomiTheme.ink)
                .fixedSize(horizontal: false, vertical: true)
            Text("\(sheet.level.frenchTitle) · \(sheet.format.frenchTitle) · \(sheet.createdAt.formatted(date: .abbreviated, time: .omitted))")
                .font(.nomi(.caption))
                .foregroundStyle(NomiTheme.ink2)
        }
    }

    private var sections: some View {
        VStack(alignment: .leading, spacing: 6) {
            sectionTitle("SECTIONS", count: sheet.sections.count)
            VStack(spacing: 0) {
                ForEach(Array(sheet.sections.enumerated()), id: \.element.id) { index, section in
                    if index > 0 { Divider().overlay(NomiTheme.line.opacity(0.6)) }
                    VStack(alignment: .leading, spacing: 6) {
                        HStack(alignment: .firstTextBaseline) {
                            Text(section.title)
                                .font(.nomi(.subheadline, weight: .semibold))
                                .foregroundStyle(NomiTheme.ink)
                            Spacer()
                            fidelityLabel(section.fidelity)
                        }
                        Text(section.body)
                            .font(.nomi(.subheadline))
                            .foregroundStyle(NomiTheme.ink2)
                            .fixedSize(horizontal: false, vertical: true)
                            .textSelection(.enabled)
                    }
                    .padding(.horizontal, 10)
                    .padding(.vertical, 9)
                }
            }
            .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
        }
    }

    private var flashcards: some View {
        VStack(alignment: .leading, spacing: 6) {
            sectionTitle("FLASHCARDS", count: sheet.flashcards.count)
            VStack(spacing: 0) {
                ForEach(Array(sheet.flashcards.enumerated()), id: \.element.id) { index, card in
                    if index > 0 { Divider().overlay(NomiTheme.line.opacity(0.6)).padding(.leading, 10) }
                    FlashcardStudyRow(card: card)
                }
            }
            .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
        }
    }

    private var quiz: some View {
        VStack(alignment: .leading, spacing: 6) {
            sectionTitle("QUIZ", count: sheet.quiz.count)
            VStack(spacing: 0) {
                ForEach(Array(sheet.quiz.enumerated()), id: \.element.id) { index, question in
                    if index > 0 { Divider().overlay(NomiTheme.line.opacity(0.6)).padding(.leading, 10) }
                    QuizStudyRow(question: question)
                }
            }
            .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
        }
    }

    private func sectionTitle(_ title: String, count: Int) -> some View {
        HStack(alignment: .firstTextBaseline) {
            Text(title)
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(NomiTheme.ink3)
            Spacer()
            Text("\(count)")
                .font(.caption2.monospaced())
                .foregroundStyle(NomiTheme.ink3)
        }
        .padding(.horizontal, 1)
    }

    private func fidelityLabel(_ fidelity: FidelityKind) -> some View {
        let label: String
        let tint: Color
        switch fidelity {
        case .source:
            label = "SOURCE"
            tint = NomiTheme.success
        case .generatedExplanation:
            label = "IA"
            tint = NomiTheme.accent
        case .hypothesis:
            label = "HYPOTHÈSE"
            tint = NomiTheme.warning
        }
        return Text(label)
            .font(.system(.caption2, design: .monospaced).weight(.bold))
            .tracking(0.6)
            .foregroundStyle(tint)
    }
}


private struct FlashcardStudyRow: View {
    let card: Flashcard
    @State private var revealed = false

    var body: some View {
        Button {
            withAnimation(.easeInOut(duration: 0.16)) { revealed.toggle() }
        } label: {
            VStack(alignment: .leading, spacing: 5) {
                HStack(alignment: .firstTextBaseline, spacing: 8) {
                    Text(card.front)
                        .font(.nomi(.subheadline, weight: .medium))
                        .foregroundStyle(NomiTheme.ink)
                        .fixedSize(horizontal: false, vertical: true)
                    Spacer(minLength: 8)
                    Image(systemName: revealed ? "eye.slash" : "eye")
                        .font(.system(size: 11, weight: .medium))
                        .foregroundStyle(NomiTheme.ink3)
                }
                if revealed {
                    Text(card.back)
                        .font(.nomi(.caption))
                        .foregroundStyle(NomiTheme.ink2)
                        .fixedSize(horizontal: false, vertical: true)
                        .transition(.opacity.combined(with: .move(edge: .top)))
                } else {
                    Text("Afficher la réponse")
                        .font(.nomi(.caption2, weight: .semibold))
                        .foregroundStyle(NomiTheme.accent)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.horizontal, 10)
            .padding(.vertical, 9)
        }
        .buttonStyle(.plain)
        .accessibilityHint(revealed ? "Masquer la réponse" : "Afficher la réponse")
    }
}

private struct QuizStudyRow: View {
    let question: QuizQuestion
    @State private var selectedIndex: Int?

    private var answered: Bool { selectedIndex != nil }
    private var isCorrect: Bool { selectedIndex == question.correctIndex }

    var body: some View {
        VStack(alignment: .leading, spacing: 7) {
            Text(question.question)
                .font(.nomi(.subheadline, weight: .semibold))
                .foregroundStyle(NomiTheme.ink)
                .fixedSize(horizontal: false, vertical: true)
            VStack(spacing: 5) {
                ForEach(Array(question.choices.enumerated()), id: \.offset) { choiceIndex, choice in
                    Button {
                        guard !answered else { return }
                        selectedIndex = choiceIndex
                    } label: {
                        HStack(alignment: .center, spacing: 8) {
                            Image(systemName: icon(for: choiceIndex))
                                .font(.system(size: 12, weight: .medium))
                                .foregroundStyle(tint(for: choiceIndex))
                            Text(choice)
                                .font(.nomi(.caption))
                                .foregroundStyle(textTint(for: choiceIndex))
                                .fixedSize(horizontal: false, vertical: true)
                            Spacer(minLength: 8)
                        }
                        .padding(.horizontal, 9)
                        .frame(minHeight: 34)
                        .background(background(for: choiceIndex), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
                        .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).stroke(border(for: choiceIndex), lineWidth: 0.7))
                    }
                    .buttonStyle(.plain)
                    .disabled(answered)
                    .accessibilityLabel(accessibilityLabel(choiceIndex: choiceIndex, choice: choice))
                }
            }
            if answered {
                VStack(alignment: .leading, spacing: 4) {
                    Text(isCorrect ? "Bonne réponse" : "À revoir")
                        .font(.nomi(.caption, weight: .semibold))
                        .foregroundStyle(isCorrect ? NomiTheme.success : NomiTheme.warning)
                    Text(question.explanation)
                        .font(.nomi(.caption))
                        .foregroundStyle(NomiTheme.ink2)
                        .fixedSize(horizontal: false, vertical: true)
                }
                .transition(.opacity)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.horizontal, 10)
        .padding(.vertical, 9)
    }

    private func accessibilityLabel(choiceIndex: Int, choice: String) -> String {
        let base = "Réponse \(choiceIndex + 1) : \(choice)"
        guard answered else { return base }
        if choiceIndex == question.correctIndex { return "\(base), bonne réponse" }
        if choiceIndex == selectedIndex { return "\(base), réponse choisie incorrecte" }
        return base
    }

    private func icon(for index: Int) -> String {
        guard answered else { return "circle" }
        if index == question.correctIndex { return "checkmark.circle.fill" }
        if index == selectedIndex { return "xmark.circle.fill" }
        return "circle"
    }

    private func tint(for index: Int) -> Color {
        guard answered else { return NomiTheme.ink3 }
        if index == question.correctIndex { return NomiTheme.success }
        if index == selectedIndex { return NomiTheme.warning }
        return NomiTheme.ink3.opacity(0.55)
    }

    private func textTint(for index: Int) -> Color {
        guard answered else { return NomiTheme.ink }
        if index == question.correctIndex || index == selectedIndex { return NomiTheme.ink }
        return NomiTheme.ink2.opacity(0.72)
    }

    private func background(for index: Int) -> Color {
        guard answered else { return NomiTheme.surface2.opacity(0.30) }
        if index == question.correctIndex { return NomiTheme.successSoft.opacity(0.82) }
        if index == selectedIndex { return NomiTheme.warningSoft.opacity(0.82) }
        return Color.clear
    }

    private func border(for index: Int) -> Color {
        guard answered else { return NomiTheme.line.opacity(0.55) }
        if index == question.correctIndex { return NomiTheme.success.opacity(0.35) }
        if index == selectedIndex { return NomiTheme.warning.opacity(0.35) }
        return NomiTheme.line.opacity(0.25)
    }
}


private struct NomiPageSheetSizing: ViewModifier {
    func body(content: Content) -> some View {
        if #available(iOS 18.0, *) {
            content.presentationSizing(.page)
        } else {
            content
        }
    }
}

/// Lecture d'une transcription persistée — texte exact, horodaté, marqué
/// « démonstration » le cas échéant. Aucune retouche : ce qui a été entendu.
struct TranscriptDetailView: View {
    let transcript: CourseTranscript
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(transcript.title)
                        .font(.nomi(.title2, weight: .bold))
                        .foregroundStyle(NomiTheme.ink)
                        .fixedSize(horizontal: false, vertical: true)
                    HStack(spacing: 7) {
                        Text(transcript.createdAt.formatted(date: .abbreviated, time: .shortened))
                            .font(.nomi(.caption))
                            .foregroundStyle(NomiTheme.ink3)
                        if transcript.isDemo {
                            Text("démonstration")
                                .font(.nomi(.caption2))
                                .foregroundStyle(NomiTheme.ink3)
                                .padding(.horizontal, 6)
                                .padding(.vertical, 2)
                                .background(NomiTheme.line.opacity(0.35), in: Capsule())
                        }
                    }
                }
                ForEach(transcript.segments) { segment in
                    VStack(alignment: .leading, spacing: 2) {
                        Text(segment.start.formattedMinutesSeconds)
                            .font(.caption2.monospaced())
                            .foregroundStyle(NomiTheme.ink3)
                        Text(segment.text)
                            .font(.nomi(.body))
                            .foregroundStyle(NomiTheme.ink)
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                    .padding(10)
                    .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
                }
            }
            .padding(.horizontal, 18)
            .padding(.top, 14)
        }
        .nomiScreenBackground()
        .toolbar {
            ToolbarItem(placement: .confirmationAction) {
                Button("Fermer") { dismiss() }
                    .font(.nomi(.subheadline, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink)
                    .padding(.horizontal, 13)
                    .padding(.vertical, 6)
                    .background(NomiTheme.surface, in: Capsule())
                    .overlay(Capsule().stroke(NomiTheme.line, lineWidth: 0.8))
            }
        }
        .safeAreaInset(edge: .bottom, spacing: 0) {
            NavigationLink {
                RevisionSheetView(sourceText: transcript.plainText, sourceTitle: transcript.title)
            } label: {
                Label("Créer une fiche", systemImage: "doc.text")
                    .font(.nomi(.subheadline, weight: .semibold))
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 12)
            }
            .buttonStyle(.plain)
            .foregroundStyle(NomiTheme.ink)
            .background(NomiTheme.surface, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).stroke(NomiTheme.line, lineWidth: 0.9))
            .padding(.horizontal, 18)
            .padding(.bottom, 10)
            .accessibilityHint("Crée une fiche de révision à partir de cette transcription")
        }
    }
}

private extension TimeInterval {
    var formattedMinutesSeconds: String {
        let total = Int(self)
        return String(format: "%02d:%02d", total / 60, total % 60)
    }
}
