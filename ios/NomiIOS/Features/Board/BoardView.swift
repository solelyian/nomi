import SwiftUI
import NomiCore

struct BoardView: View {
    @EnvironmentObject private var state: AppState
    @Environment(\.dynamicTypeSize) private var dynamicTypeSize
    @State private var phrase = ""
    @State private var editingTask: WorkTask?
    @State private var doneExpanded = false

    private var focusLinkedTask: WorkTask? {
        guard let session = state.focusSession, session.status != .finished else { return nil }
        return state.tasks.first { $0.column != .done && $0.title == session.objective }
    }

    private var openTasksSorted: [WorkTask] {
        state.tasks
            .filter { $0.column != .done && $0.id != focusLinkedTask?.id }
            .sorted { lhs, rhs in
                if lhs.priority != rhs.priority { return lhs.priority > rhs.priority }
                switch (lhs.dueDate, rhs.dueDate) {
                case let (l?, r?): return l < r
                case (_?, nil): return true
                case (nil, _?): return false
                default: return lhs.title < rhs.title
                }
            }
    }

    private var doneTasks: [WorkTask] {
        state.tasks.filter { $0.column == .done }
    }

    private var trimmedPhrase: String {
        phrase.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    var body: some View {
        Group {
            if horizontalSizeClass == .regular {
                // iPad : vrai kanban trois colonnes — la largeur le permet,
                // et le glisser-déposer est la grammaire attendue sur iPad.
                kanbanBody
            } else {
                // iPhone (compact) : la liste unique historique, inchangée.
                listBody
            }
        }
        .nomiScreenBackground()
        .sheet(item: $editingTask) { task in
            TaskDetailView(task: task) { updated in state.updateTask(updated) }
        }
    }

    private var listBody: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                header
                composer
                if focusLinkedTask != nil { inProgressSection }
                todoSection
                if !doneTasks.isEmpty { doneSection }
            }
            .padding(.horizontal, 18)
            .padding(.top, 14)
            .nomiBottomContentInset()
        }
    }

    // MARK: — Kanban iPad

    private var kanbanBody: some View {
        VStack(alignment: .leading, spacing: 14) {
            header
            composer
            HStack(alignment: .top, spacing: 16) {
                kanbanColumn(
                    title: "À FAIRE",
                    count: "\(openTasksSorted.count) · \(columnLoad(openTasksSorted))",
                    live: false,
                    tasks: openTasksSorted,
                    column: .todo,
                    emptyText: "Déposez une tâche ici pour la remettre à faire."
                )
                kanbanLiveColumn
                kanbanColumn(
                    title: "TERMINÉES",
                    count: "\(doneTasks.count)",
                    live: false,
                    tasks: doneTasks,
                    column: .done,
                    emptyText: "Les tâches terminées arrivent ici."
                )
            }
            .frame(maxHeight: .infinity)
        }
        .padding(.horizontal, 22)
        .padding(.top, 14)
        .padding(.bottom, 20)
    }

    private func columnLoad(_ tasks: [WorkTask]) -> String {
        let minutes = tasks.compactMap(\.estimateMinutes).reduce(0, +)
        guard minutes > 0 else { return "durée libre" }
        return state.renderDuration(minutes: Double(minutes))
    }

    private func kanbanColumn(title: String, count: String, live: Bool, tasks: [WorkTask], column: WorkColumn, emptyText: String) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .firstTextBaseline) {
                Text(title)
                    .font(.nomi(.caption2, weight: .bold))
                    .tracking(1.1)
                    .foregroundStyle(live ? NomiTheme.mousse : NomiTheme.ink3)
                Spacer()
                Text(count)
                    .font(.caption2.monospaced())
                    .foregroundStyle(NomiTheme.ink3)
            }
            .padding(.horizontal, 4)

            ScrollView {
                VStack(spacing: 8) {
                    ForEach(tasks) { task in
                        kanbanCard(task)
                    }
                    if tasks.isEmpty {
                        Text(emptyText)
                            .font(.nomi(.caption))
                            .foregroundStyle(NomiTheme.ink3)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .padding(12)
                    }
                }
                .padding(.vertical, 2)
            }
            .scrollIndicators(.hidden)

            if column == .todo {
                Text("+ Nouvelle tâche ci-dessus")
                    .font(.nomi(.caption))
                    .foregroundStyle(NomiTheme.ink3)
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 11)
                    .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(style: StrokeStyle(lineWidth: 1, dash: [5, 4])).foregroundStyle(NomiTheme.ink3.opacity(0.5)))
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .padding(10)
        .background(NomiTheme.surface2.opacity(0.35), in: RoundedRectangle(cornerRadius: 18, style: .continuous))
        .dropDestination(for: String.self) { items, _ in
            guard let idString = items.first, let id = UUID(uuidString: idString),
                  let task = state.tasks.first(where: { $0.id == id }) else { return false }
            state.moveTask(task, to: column)
            return true
        }
    }

    /// Colonne EN COURS — liée au focus. Déposer une tâche ici démarre
    /// son focus, comme validé sur maquette.
    private var kanbanLiveColumn: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .firstTextBaseline) {
                Text("EN COURS")
                    .font(.nomi(.caption2, weight: .bold))
                    .tracking(1.1)
                    .foregroundStyle(NomiTheme.mousse)
                Spacer()
                Text(focusLinkedTask != nil ? "1" : "0")
                    .font(.caption2.monospaced())
                    .foregroundStyle(NomiTheme.ink3)
            }
            .padding(.horizontal, 4)

            if let task = focusLinkedTask {
                kanbanCard(task, live: true)
                Text("Le focus est lié à cette tâche.")
                    .font(.nomi(.caption2))
                    .foregroundStyle(NomiTheme.ink3)
                    .padding(.horizontal, 4)
            } else {
                VStack(spacing: 6) {
                    Image(systemName: "timer")
                        .font(.system(size: 20, weight: .semibold))
                        .foregroundStyle(NomiTheme.mousse.opacity(0.6))
                    Text("Déposez une tâche ici — le focus démarre")
                        .font(.nomi(.caption))
                        .foregroundStyle(NomiTheme.ink3)
                        .multilineTextAlignment(.center)
                }
                .frame(maxWidth: .infinity)
                .padding(.vertical, 30)
                .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(style: StrokeStyle(lineWidth: 1, dash: [5, 4])).foregroundStyle(NomiTheme.mousse.opacity(0.4)))
            }
            Spacer(minLength: 0)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .padding(10)
        .background(NomiTheme.mousse.opacity(0.06), in: RoundedRectangle(cornerRadius: 18, style: .continuous))
        .dropDestination(for: String.self) { items, _ in
            guard let idString = items.first, let id = UUID(uuidString: idString),
                  let task = state.tasks.first(where: { $0.id == id }) else { return false }
            if state.focusSession == nil {
                state.startFocus(objective: task.title)
            }
            state.moveTask(task, to: .doing)
            return true
        }
    }

    private func kanbanCard(_ task: WorkTask, live: Bool = false) -> some View {
        BoardTaskRow(
            task: task,
            liveFocus: live,
            toggle: { toggle(task) },
            focus: { state.startFocus(objective: task.title) },
            edit: { editingTask = task },
            move: { column in state.moveTask(task, to: column) },
            split: { state.splitTask(task) },
            delete: { state.deleteTask(task) }
        )
        .draggable(task.id.uuidString)
    }

    private var header: some View {
        HStack(alignment: .bottom) {
            VStack(alignment: .leading, spacing: 4) {
                Text("Tableau")
                    .font(.nomi(.largeTitle, weight: .bold))
                    .tracking(-0.7)
                    .foregroundStyle(NomiTheme.ink)
                Text(openCountLabel)
                    .font(.nomi(.caption))
                    .foregroundStyle(NomiTheme.ink2)
            }
            Spacer()
        }
    }

    private var openCountLabel: String {
        var parts: [String] = []
        let open = openTasksSorted.count
        parts.append(open == 1 ? "1 à faire" : "\(open) à faire")
        if focusLinkedTask != nil { parts.append("1 en cours") }
        let done = doneTasks.count
        if done > 0 { parts.append(done == 1 ? "1 terminée" : "\(done) terminées") }
        return parts.joined(separator: " · ")
    }

    private var composerHint: String {
        guard !trimmedPhrase.isEmpty else {
            return "Ex. « Envoyer le compte rendu demain 30 min important »"
        }
        let parsed = TaskPhraseParser.parse(trimmedPhrase)
        var parts: [String] = []
        if let dueDate = parsed.dueDate { parts.append(NomiDateCopy.dueLabel(dueDate)) }
        if let estimate = parsed.estimateMinutes { parts.append("\(estimate) min") }
        if parsed.priority != .normal { parts.append("priorité \(parsed.priority.frenchTitle.lowercased())") }
        return parts.isEmpty ? "Sera ajoutée dans À faire." : parts.joined(separator: " · ")
    }

    private var composer: some View {
        VStack(alignment: .leading, spacing: 5) {
            HStack(spacing: 9) {
                Image(systemName: "plus")
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink3)
                TextField("Nouvelle tâche…", text: $phrase)
                    .textFieldStyle(.plain)
                    .font(.nomi(.subheadline))
                    .foregroundStyle(NomiTheme.ink)
                    .submitLabel(.done)
                    .onSubmit(add)
                if !trimmedPhrase.isEmpty {
                    Button("Ajouter", action: add)
                        .buttonStyle(.nomiCompact)
                        .accessibilityLabel("Ajouter la tâche")
                }
            }
            .padding(.horizontal, 11)
            .frame(minHeight: 46)
            .background(NomiTheme.surface.opacity(0.94), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(style: StrokeStyle(lineWidth: 1, dash: [5, 4])).foregroundStyle(NomiTheme.ink3.opacity(0.5)))
            Text(composerHint)
                .font(.nomi(.caption2))
                .foregroundStyle(trimmedPhrase.isEmpty ? NomiTheme.ink3 : NomiTheme.accent)
                .padding(.leading, 34)
                .lineLimit(dynamicTypeSize.isAccessibilitySize ? 2 : 1)
        }
    }

    private func sectionLabel(_ title: String, count: String, live: Bool = false) -> some View {
        HStack(alignment: .firstTextBaseline) {
            Text(title)
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(live ? NomiTheme.mousse : NomiTheme.ink3)
            Spacer()
            Text(count)
                .font(.caption2.monospaced())
                .foregroundStyle(NomiTheme.ink3)
        }
        .padding(.horizontal, 1)
    }

    private var inProgressSection: some View {
        VStack(alignment: .leading, spacing: 6) {
            sectionLabel("● EN COURS", count: "focus actif", live: true)
            if let task = focusLinkedTask {
                BoardTaskRow(
                    task: task,
                    liveFocus: true,
                    toggle: { toggle(task) },
                    focus: { state.startFocus(objective: task.title) },
                    edit: { editingTask = task },
                    move: { column in state.moveTask(task, to: column) },
                    split: { state.splitTask(task) },
                    delete: { state.deleteTask(task) }
                )
            }
        }
    }

    @Environment(\.horizontalSizeClass) private var horizontalSizeClass

    private func todoRow(_ task: WorkTask) -> BoardTaskRow {
        BoardTaskRow(
            task: task,
            liveFocus: false,
            toggle: { toggle(task) },
            focus: { state.startFocus(objective: task.title) },
            edit: { editingTask = task },
            move: { column in state.moveTask(task, to: column) },
            split: { state.splitTask(task) },
            delete: { state.deleteTask(task) }
        )
    }

    private var todoSection: some View {
        VStack(alignment: .leading, spacing: 6) {
            sectionLabel("À FAIRE", count: "\(openTasksSorted.count)")
            VStack(spacing: 8) {
                if horizontalSizeClass == .regular {
                    LazyVGrid(columns: [GridItem(.flexible(), spacing: 10), GridItem(.flexible(), spacing: 10)], spacing: 8) {
                        ForEach(openTasksSorted) { task in
                            todoRow(task)
                        }
                    }
                } else {
                    ForEach(openTasksSorted) { task in
                        todoRow(task)
                    }
                }
                if openTasksSorted.isEmpty {
                    VStack(alignment: .leading, spacing: 5) {
                        Text("Aucune tâche à faire")
                            .font(.nomi(.subheadline, weight: .semibold))
                            .foregroundStyle(NomiTheme.ink)
                        Text(focusLinkedTask != nil ? "La tâche en cours est plus haut." : "Ajoutez une tâche ci-dessus ou depuis l'entrée de commande.")
                            .font(.nomi(.caption))
                            .foregroundStyle(NomiTheme.ink3)
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(13)
                    .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 15, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 15, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
                }
            }
        }
    }

    private var doneSection: some View {
        VStack(alignment: .leading, spacing: 6) {
            Button {
                withAnimation(.easeInOut(duration: 0.2)) { doneExpanded.toggle() }
            } label: {
                HStack(spacing: 7) {
                    Image(systemName: "checkmark")
                        .font(.system(size: 10, weight: .bold))
                        .foregroundStyle(NomiTheme.mousse)
                    Text(doneExpanded ? "Terminées" : doneTasks.count == 1 ? "1 terminée" : "\(doneTasks.count) terminées")
                        .font(.nomi(.subheadline, weight: .medium))
                        .foregroundStyle(NomiTheme.ink2)
                    Spacer()
                    Image(systemName: doneExpanded ? "chevron.up" : "chevron.down")
                        .font(.system(size: 10, weight: .bold))
                        .foregroundStyle(NomiTheme.ink2)
                        .frame(width: 22, height: 22)
                        .background(NomiTheme.line.opacity(0.4), in: Circle())
                }
                .padding(.horizontal, 13)
                .padding(.vertical, 10)
                .background(NomiTheme.surface2.opacity(0.7), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).stroke(NomiTheme.line.opacity(0.6), lineWidth: 0.7))
            }
            .buttonStyle(.plain)
            .accessibilityLabel(doneExpanded ? "Replier les tâches terminées" : "Déplier les tâches terminées")

            if doneExpanded {
                VStack(spacing: 8) {
                    ForEach(doneTasks) { task in
                        BoardTaskRow(
                            task: task,
                            liveFocus: false,
                            toggle: { toggle(task) },
                            focus: { state.startFocus(objective: task.title) },
                            edit: { editingTask = task },
                            move: { column in state.moveTask(task, to: column) },
                            split: { state.splitTask(task) },
                            delete: { state.deleteTask(task) }
                        )
                    }
                }
            }
        }
    }

    private func add() {
        let cleaned = phrase.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !cleaned.isEmpty else { return }
        state.addTask(from: cleaned)
        phrase = ""
    }

    private func toggle(_ task: WorkTask) {
        if task.column == .done {
            state.moveTask(task, to: .todo)
        } else {
            state.moveTask(task, to: .done)
        }
    }
}

private struct BoardTaskRow: View {
    @EnvironmentObject private var state: AppState
    let task: WorkTask
    let liveFocus: Bool
    let toggle: () -> Void
    let focus: () -> Void
    let edit: () -> Void
    let move: (WorkColumn) -> Void
    let split: () -> Void
    let delete: () -> Void

    private var isDone: Bool { task.column == .done }

    var body: some View {
        HStack(alignment: .top, spacing: 11) {
            Button(action: toggle) {
                Image(systemName: isDone ? "checkmark.circle.fill" : "circle")
                    .font(.system(size: 21, weight: .regular))
                    .foregroundStyle(isDone ? NomiTheme.mousse : liveFocus ? NomiTheme.mousse : NomiTheme.ink3)
                    .padding(.top, 1)
            }
            .buttonStyle(.plain)
            .accessibilityLabel(isDone ? "Rouvrir \(task.title)" : "Terminer \(task.title)")

            VStack(alignment: .leading, spacing: 5) {
                Text(task.title)
                    .font(.nomi(.subheadline, weight: .semibold))
                    .foregroundStyle(isDone ? NomiTheme.ink3 : NomiTheme.ink)
                    .strikethrough(isDone, color: NomiTheme.ink3)
                    .fixedSize(horizontal: false, vertical: true)
                ChipsFlow(spacing: 5) {
                    if liveFocus, let session = state.focusSession {
                        TimelineView(.periodic(from: .now, by: 1)) { context in
                            HStack(spacing: 4) {
                                Circle().fill(NomiTheme.mousse).frame(width: 5, height: 5)
                                Text(focusElapsed(session, at: context.date))
                                    .font(.system(.caption2, design: .monospaced).weight(.bold))
                            }
                            .foregroundStyle(NomiTheme.mousse)
                            .padding(.horizontal, 7)
                            .padding(.vertical, 2.5)
                            .background(NomiTheme.mousse.opacity(0.12), in: RoundedRectangle(cornerRadius: 6, style: .continuous))
                        }
                    }
                    if let estimate = task.estimateMinutes {
                        chip(liveFocus ? "\(state.renderDuration(minutes: Double(estimate))) estimées" : state.renderDuration(minutes: Double(estimate)))
                    }
                    if let dueDate = task.dueDate {
                        dueChip(dueDate)
                    }
                    if !isDone && task.priority != .normal {
                        Text(task.priority >= .high ? "P1" : "P2")
                            .font(.system(.caption2, design: .monospaced).weight(.bold))
                            .foregroundStyle(task.priority >= .high ? NomiTheme.accent : NomiTheme.warning)
                            .padding(.horizontal, 7)
                            .padding(.vertical, 2.5)
                            .background((task.priority >= .high ? NomiTheme.accent : NomiTheme.warning).opacity(0.12), in: RoundedRectangle(cornerRadius: 6, style: .continuous))
                    }
                }
            }
            Spacer(minLength: 6)
        }
        .padding(.horizontal, 13)
        .padding(.vertical, 12)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: 15, style: .continuous)
                .fill(liveFocus
                    ? LinearGradient(colors: [NomiTheme.mousse.opacity(0.08), NomiTheme.surface.opacity(0.97)], startPoint: .top, endPoint: .bottom)
                    : LinearGradient(colors: [NomiTheme.surface.opacity(0.95), NomiTheme.surface.opacity(0.95)], startPoint: .top, endPoint: .bottom))
        )
        .overlay(
            RoundedRectangle(cornerRadius: 15, style: .continuous)
                .stroke(liveFocus ? NomiTheme.mousse.opacity(0.45) : NomiTheme.line.opacity(0.82), lineWidth: liveFocus ? 1 : 0.8)
        )
        .contentShape(RoundedRectangle(cornerRadius: 15, style: .continuous))
        .onTapGesture(perform: edit)
        .contextMenu {
            Button("Modifier", systemImage: "pencil", action: edit)
            if !liveFocus {
                Button("Démarrer un focus", systemImage: "timer", action: focus)
            }
            Button("Diviser en étapes", systemImage: "arrow.branch", action: split)
            ForEach(WorkColumn.allCases, id: \.self) { column in
                Button("Déplacer vers \(column.frenchTitle)") { move(column) }
            }
            Button("Supprimer", systemImage: "trash", role: .destructive, action: delete)
        }
        .accessibilityHint("Appui long pour les actions")
    }

    private func chip(_ text: String) -> some View {
        Text(text)
            .font(.nomi(.caption2))
            .foregroundStyle(NomiTheme.ink2)
            .padding(.horizontal, 7)
            .padding(.vertical, 2.5)
            .background(NomiTheme.surface2, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    }

    private func dueChip(_ date: Date) -> some View {
        let late = date < .now && !Calendar.current.isDateInToday(date) && !isDone
        return Text(late ? "en retard · \(NomiDateCopy.dueLabel(date))" : NomiDateCopy.dueLabel(date))
            .font(.nomi(.caption2, weight: .semibold))
            .foregroundStyle(late ? NomiTheme.accent : NomiTheme.warning)
            .padding(.horizontal, 7)
            .padding(.vertical, 2.5)
            .background((late ? NomiTheme.accent : NomiTheme.warning).opacity(0.1), in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    }

    private func focusElapsed(_ session: FocusSession, at date: Date) -> String {
        let activePause = session.status == .paused ? date.timeIntervalSince(session.pausedAt ?? date) : 0
        let seconds = max(0, Int(date.timeIntervalSince(session.startedAt) - session.pausedSeconds - activePause))
        return String(format: "%02d:%02d", seconds / 60, seconds % 60)
    }
}

private enum NomiDateCopy {
    static func dueLabel(_ date: Date) -> String {
        let calendar = Calendar.current
        if calendar.isDateInToday(date) { return "aujourd’hui" }
        if calendar.isDateInTomorrow(date) { return "demain" }
        if calendar.isDateInYesterday(date) { return "hier" }
        if calendar.isDate(date, equalTo: .now, toGranularity: .year) {
            return date.formatted(.dateTime.day().month(.abbreviated)).lowercased()
        }
        return date.formatted(date: .abbreviated, time: .omitted)
    }
}

struct TaskDetailView: View {
    @Environment(\.dismiss) private var dismiss
    @State private var task: WorkTask
    @State private var hasDueDate: Bool
    let onSave: (WorkTask) -> Void

    init(task: WorkTask, onSave: @escaping (WorkTask) -> Void) {
        _task = State(initialValue: task)
        _hasDueDate = State(initialValue: task.dueDate != nil)
        self.onSave = onSave
    }

    var body: some View {
        NavigationStack {
            Form {
                Section("Tâche") {
                    TextField("Titre", text: $task.title, axis: .vertical)
                    Picker("Priorité", selection: $task.priority) {
                        ForEach(WorkPriority.allCases, id: \.self) { priority in
                            Text(priority.frenchTitle).tag(priority)
                        }
                    }
                    Stepper("Estimation : \(task.estimateMinutes ?? 0) min", value: Binding(
                        get: { task.estimateMinutes ?? 0 },
                        set: { task.estimateMinutes = $0 }
                    ), in: 0...480, step: 5)
                }
                Section("Échéance") {
                    Toggle("Date d'échéance", isOn: $hasDueDate)
                    if hasDueDate {
                        DatePicker("Date", selection: Binding(
                            get: { task.dueDate ?? .now },
                            set: { task.dueDate = $0 }
                        ), displayedComponents: [.date])
                    }
                }
                Section("Notes") {
                    TextEditor(text: $task.notes)
                        .frame(minHeight: 120)
                }
            }
            .navigationTitle("Détail")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Annuler") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Enregistrer") {
                        if hasDueDate && task.dueDate == nil {
                            task.dueDate = Calendar.current.startOfDay(for: .now)
                        } else if !hasDueDate {
                            task.dueDate = nil
                        }
                        onSave(task)
                        dismiss()
                    }
                    .disabled(task.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }
            }
        }
    }
}

/// Disposition fluide des étiquettes — les chips passent à la ligne au lieu
/// d'être compressées en colonnes illisibles dans les cartes étroites
/// (kanban iPad en portrait notamment).
private struct ChipsFlow: Layout {
    var spacing: CGFloat = 5

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let maxWidth = proposal.width ?? .infinity
        var x: CGFloat = 0
        var y: CGFloat = 0
        var rowHeight: CGFloat = 0
        for subview in subviews {
            let size = subview.sizeThatFits(.unspecified)
            if x + size.width > maxWidth, x > 0 {
                x = 0
                y += rowHeight + spacing
                rowHeight = 0
            }
            x += size.width + spacing
            rowHeight = max(rowHeight, size.height)
        }
        return CGSize(width: maxWidth, height: y + rowHeight)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var x = bounds.minX
        var y = bounds.minY
        var rowHeight: CGFloat = 0
        for subview in subviews {
            let size = subview.sizeThatFits(.unspecified)
            if x + size.width > bounds.maxX, x > bounds.minX {
                x = bounds.minX
                y += rowHeight + spacing
                rowHeight = 0
            }
            subview.place(at: CGPoint(x: x, y: y), proposal: ProposedViewSize(size))
            x += size.width + spacing
            rowHeight = max(rowHeight, size.height)
        }
    }
}
