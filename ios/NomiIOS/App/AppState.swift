import Combine
import Foundation
import NomiCore

private struct ProductivitySnapshot: Codable {
    var revisionSheets: [RevisionSheet]
    var tasks: [WorkTask]
    var agenda: [AgendaEvent]
    var routines: [NomiRoutine]
    var focusSession: FocusSession?
    var focusHistory: [FocusSession]
    var threads: [ChatThread]
    var activeThreadID: UUID?
    var preferredDetailLevel: RevisionDetailLevel
    var preferredFormat: RevisionFormat
    var allowRemoteAI: Bool
    var transcriptionLanguage: String
    var transcripts: [CourseTranscript]?
    var numberMode: String?
    var dayStructure: DayStructure?
    var onboarded: Bool?
    var dismissedSuggestions: [String: String]?
}

enum GemmaAvailabilityError: LocalizedError {
    case modelNotInstalled

    var errorDescription: String? {
        switch self {
        case .modelNotInstalled:
            "Je ne peux pas encore répondre à ce genre de demande : le modèle local Gemma 4 n'est pas installé. Ouvrez Réglages › Gemma 4 local pour le télécharger une fois (2,6 Go, de préférence en Wi-Fi) — tout est ensuite traité sur votre iPhone."
        }
    }
}

@MainActor
final class AppState: ObservableObject {
    @Published var revisionSheets: [RevisionSheet] { didSet { persist() } }
    @Published var transcripts: [CourseTranscript] { didSet { persist() } }
    /// Vrai quand le fichier d'état existait mais n'a pas pu être relu — surface
    /// honnête au lieu d'une perte silencieuse.
    @Published var stateCorrupted = false
    @Published var preferredDetailLevel: RevisionDetailLevel = .standard { didSet { persist() } }
    @Published var preferredFormat: RevisionFormat = .sheet { didSet { persist() } }
    @Published var allowRemoteAI = false { didSet { persist() } }
    @Published var transcriptionLanguage = "fr-FR" { didSet { persist() } }
    /// Mode de lecture des nombres choisi à l'onboarding — jamais imposé,
    /// les chiffres restent disponibles partout en mode « figures ».
    @Published var numberMode: NumberMode = .words { didSet { persist() } }
    @Published var dayStructure: DayStructure = .default { didSet { persist() } }
    @Published var onboarded = false { didSet { persist() } }

    @Published var tasks: [WorkTask] { didSet { persist() } }
    @Published var agenda: [AgendaEvent] { didSet { persist() } }
    @Published var routines: [NomiRoutine] { didSet { persist() } }
    @Published var focusSession: FocusSession? { didSet { persist() } }
    @Published var focusHistory: [FocusSession] = [] { didSet { persist() } }

    // MARK: — Adaptation : comment les nombres sont dits

    func renderDuration(minutes: Double) -> String {
        ReadableNumbers.duration(minutes: minutes, mode: numberMode)
    }

    func renderClock(_ time: Date, now: Date = .now) -> String {
        ReadableNumbers.clock(time, now: now, mode: numberMode, day: dayStructure.isValid ? dayStructure : .default)
    }

    /// Rythme personnel mesuré — réel vs estimé sur les sessions de focus
    /// terminées dont la tâche portait une estimation. Déterministe, aucune
    /// IA : de l'arithmétique sur ce qui s'est réellement passé. Nil tant que
    /// moins de trois mesures existent — en dessous, dire quoi que ce soit
    /// serait de l'invention.
    var personalPaceRatio: Double? {
        var ratios: [Double] = []
        for session in focusHistory {
            guard let endedAt = session.endedAt,
                  let task = tasks.first(where: { $0.title == session.objective }),
                  let estimate = task.estimateMinutes, estimate > 0 else { continue }
            let actual = max(0, endedAt.timeIntervalSince(session.startedAt) - session.pausedSeconds) / 60
            if actual >= 3 { ratios.append(actual / Double(estimate)) }
        }
        guard ratios.count >= 3 else { return nil }
        // Médiane sur les douze dernières mesures, bornée — une session
        // aberrante (pause oubliée, interruption) ne fausse pas le rythme.
        let recent = ratios.suffix(12).sorted()
        let median: Double
        if recent.count % 2 == 1 {
            median = recent[recent.count / 2]
        } else {
            median = (recent[recent.count / 2 - 1] + recent[recent.count / 2]) / 2
        }
        return min(2.5, max(0.5, median))
    }
    @Published var threads: [ChatThread] { didSet { persist() } }
    @Published var activeThreadID: ChatThread.ID? { didSet { persist() } }
    var conversationDrafts: [UUID: String] = [:]
    @Published var dayStartHour = 8
    @Published var dayEndHour = 18
    @Published var isGeneratingReply = false
    /// Tâche de génération en cours — annulée au nouveau fil ou à l'envoi
    /// suivant pour ne jamais laisser une réponse orpheline se matérialiser.
    private var generationTask: Task<Void, Never>?

    let revisionService: any RevisionService
    let demoTranscriptionService: any LiveTranscriptionService
    let liveTranscriptionModel: LiveTranscriptionViewModel
    let gemmaManager: GemmaModelManager
    let gemmaRuntime: GemmaRuntime
    private var cancellables: Set<AnyCancellable> = []
    private var suppressPersistence = false

    init(
        revisionService: any RevisionService = MockRevisionService(),
        demoTranscriptionService: any LiveTranscriptionService = MockLiveTranscriptionService(),
        gemmaManager: GemmaModelManager? = nil,
        gemmaRuntime: GemmaRuntime = GemmaRuntime()
    ) {
        self.revisionService = revisionService
        self.demoTranscriptionService = demoTranscriptionService
        self.gemmaManager = gemmaManager ?? GemmaModelManager()
        self.gemmaRuntime = gemmaRuntime
        self.liveTranscriptionModel = LiveTranscriptionViewModel(demoService: demoTranscriptionService)
        let stored = Self.loadSnapshot()
        self.revisionSheets = stored?.revisionSheets ?? []

        // Premier lancement : états vides honnêtes — jamais de fausses tâches,
        // faux événements ou fausses routines présentés comme les siens.
        self.tasks = stored?.tasks ?? []
        self.agenda = stored?.agenda ?? []
        self.routines = stored?.routines ?? []
        let thread = ChatThread(title: "Nouvelle conversation", messages: [
            ChatMessage(role: .assistant, text: "Bonjour, je peux planifier, vérifier, apprendre et résumer. Installez Gemma 4 local dans Réglages pour activer la génération IA sur appareil ; aucun contenu ne quitte alors votre iPhone.")
        ])
        if let storedThreads = stored?.threads, !storedThreads.isEmpty {
            self.threads = storedThreads
        } else {
            self.threads = [thread]
        }
        self.activeThreadID = stored?.activeThreadID ?? thread.id
        self.focusSession = stored?.focusSession
        self.focusHistory = stored?.focusHistory ?? []
        self.preferredDetailLevel = stored?.preferredDetailLevel ?? .standard
        self.preferredFormat = stored?.preferredFormat ?? .sheet
        self.allowRemoteAI = stored?.allowRemoteAI ?? false
        self.transcriptionLanguage = stored?.transcriptionLanguage ?? "fr-FR"
        self.transcripts = stored?.transcripts ?? []
        self.numberMode = NumberMode(rawValue: stored?.numberMode ?? "") ?? .words
        self.dayStructure = stored?.dayStructure ?? .default
        if focusSession == nil {
            TaskReminders.syncAll(tasks, dayStartMinutes: dayStructure.startMinutes)
        }
        scheduleEndOfDayRecap()
        self.onboarded = stored?.onboarded ?? false
        self.dismissedSuggestions = stored?.dismissedSuggestions ?? [:]
        self.stateCorrupted = Self.stateFileExistsButUnreadable
        enforceFocusCap()
        self.liveTranscriptionModel.onTranscriptComplete = { [weak self] transcript in
            self?.transcripts.insert(transcript, at: 0)
        }
        self.liveTranscriptionModel.languageProvider = { [weak self] in
            self?.transcriptionLanguage ?? "fr-FR"
        }
        self.gemmaManager.objectWillChange
            .sink { [weak self] _ in
                Task { @MainActor in self?.objectWillChange.send() }
            }
            .store(in: &cancellables)
    }

    private static var snapshotURL: URL {
        URL.applicationSupportDirectory.appendingPathComponent("Nomi/productivity-state.json")
    }

    /// Vrai quand le fichier existe mais ne se décode pas — la corruption est
    /// surfacée (`stateCorrupted`) au lieu de passer pour un premier lancement.
    private static var stateFileExistsButUnreadable = false

    private static func loadSnapshot() -> ProductivitySnapshot? {
        guard let data = try? Data(contentsOf: snapshotURL) else { return nil }
        if let decoded = try? JSONDecoder().decode(ProductivitySnapshot.self, from: data) {
            return decoded
        }
        // Le fichier illisible est conservé sous un nom daté — rien n'est
        // écrasé, la récupération manuelle reste possible.
        stateFileExistsButUnreadable = true
        let stamp = ISO8601DateFormatter().string(from: .now).replacingOccurrences(of: ":", with: "-")
        let backup = snapshotURL.deletingLastPathComponent().appendingPathComponent("productivity-state-corrompu-\(stamp).json")
        try? FileManager.default.copyItem(at: snapshotURL, to: backup)
        return nil
    }

    private func persist() {
        guard !suppressPersistence else { return }
        let snapshot = ProductivitySnapshot(
            revisionSheets: revisionSheets,
            tasks: tasks,
            agenda: agenda,
            routines: routines,
            focusSession: focusSession,
            focusHistory: focusHistory,
            threads: threads,
            activeThreadID: activeThreadID,
            preferredDetailLevel: preferredDetailLevel,
            preferredFormat: preferredFormat,
            allowRemoteAI: allowRemoteAI,
            transcriptionLanguage: transcriptionLanguage,
            transcripts: transcripts,
            numberMode: numberMode.rawValue,
            dayStructure: dayStructure,
            onboarded: onboarded,
            dismissedSuggestions: dismissedSuggestions
        )
        guard let data = try? JSONEncoder().encode(snapshot) else { return }
        let url = Self.snapshotURL
        try? FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try? data.write(to: url, options: [.atomic, .completeFileProtection])
    }

    var openTasks: [WorkTask] { tasks.filter { $0.column != .done } }
    var todayTasks: [WorkTask] {
        let calendar = Calendar.current
        return openTasks.filter { task in
            guard let dueDate = task.dueDate else { return false }
            return calendar.isDateInToday(dueDate) || dueDate < .now
        }
    }
    var nextAgendaEvent: AgendaEvent? { agenda.filter { $0.end > .now }.sorted { $0.start < $1.start }.first }
    var activeThread: ChatThread? { threads.first { $0.id == activeThreadID } ?? threads.first }
    var readyRoutine: NomiRoutine? { routines.first { $0.isDue(at: .now) } }


    func makeRevision(from source: String, sourceTitle: String, level: RevisionDetailLevel, format: RevisionFormat) async throws -> RevisionSheet {
        if let modelURL = gemmaManager.selectedModelURL {
            do {
                return try await GemmaRevisionService(runtime: gemmaRuntime, modelURL: modelURL).makeRevision(from: source, sourceTitle: sourceTitle, level: level, format: format)
            } catch {
                gemmaManager.runtimeNotice = "Gemma 4 n'a pas pu générer cette fiche ; le mode extractif local a été utilisé."
            }
        } else {
            // Sans modèle installé, la fiche est extractive — elle ne contient que
            // des phrases du cours lui-même, et l'utilisateur doit le savoir.
            gemmaManager.runtimeNotice = "Fiche extractive : Gemma 4 n'est pas installé, seules les phrases exactes du cours sont reprises — rien n'est généré. Installez le modèle dans Réglages pour des fiches enrichies."
        }
        return try await revisionService.makeRevision(from: source, sourceTitle: sourceTitle, level: level, format: format)
    }

    func addSheet(_ sheet: RevisionSheet) {
        revisionSheets.insert(sheet, at: 0)
    }

    @discardableResult
    func rescueDay() -> String {
        let calendar = Calendar.current
        guard let tomorrow = calendar.date(byAdding: .day, value: 1, to: calendar.startOfDay(for: .now)) else { return "Impossible de calculer la date de report." }
        var deferred = 0
        for index in tasks.indices where tasks[index].column != .done {
            let priority = tasks[index].priority
            let dueDate = tasks[index].dueDate
            let occupiesToday = dueDate.map { $0 < tomorrow } ?? true
            if priority <= .normal && occupiesToday {
                tasks[index].dueDate = tomorrow
                if !tasks[index].notes.contains("Reporté par Sauver ma journée.") {
                    tasks[index].notes += "\nReporté par Sauver ma journée."
                }
                deferred += 1
            }
        }
        let kept = openTasks.filter { task in
            guard let dueDate = task.dueDate else { return task.priority >= .high }
            return dueDate < tomorrow || task.priority >= .high
        }.count
        let deferredLabel = deferred == 1 ? "1 tâche normale reportée" : "\(deferred) tâches normales reportées"
        let keptLabel = kept == 1 ? "1 priorité conservée" : "\(kept) priorités conservées"
        return "\(deferredLabel) à demain ; \(keptLabel) aujourd'hui."
    }

    func addTask(from phrase: String) {
        let task = TaskPhraseParser.parse(phrase)
        tasks.insert(task, at: 0)
        syncReminder(for: task)
    }

    // MARK: — Briefing du matin (à la demande — jamais silencieux)

    /// Les faits du briefing sont calculés, jamais générés : nombre de tâches,
    /// échéances, rythme mesuré. Gemma peut ensuite les rédiger en phrases —
    /// l'IA habille les faits, elle ne les invente pas.
    var briefingFacts: [String] {
        var facts: [String] = []
        let open = openTasks
        facts.append(open.isEmpty ? "Aucune tâche ouverte." : (open.count == 1 ? "1 tâche ouverte." : "\(open.count) tâches ouvertes."))
        let calendar = Calendar.current
        let today = open.filter { $0.dueDate.map { calendar.isDateInToday($0) } ?? false }
        if !today.isEmpty {
            facts.append("\(today.count) à échéance aujourd'hui : \(today.prefix(2).map { $0.title }.joined(separator: ", ")).")
        }
        let overdue = open.filter { ($0.dueDate ?? .distantFuture) < calendar.startOfDay(for: .now) }
        if !overdue.isEmpty {
            facts.append(overdue.count == 1 ? "1 en retard." : "\(overdue.count) en retard.")
        }
        if let pace = personalPaceRatio {
            facts.append("Rythme mesuré : vos tâches prennent plutôt \(ReadableNumbers.pace(pace)).")
        }
        let minutes = focusHistory.filter { calendar.isDateInToday($0.startedAt) }.reduce(0) { total, session in total + Int((max(0, (session.endedAt ?? .now).timeIntervalSince(session.startedAt) - session.pausedSeconds)) / 60) }
        if minutes > 0 {
            facts.append("Déjà \(renderDuration(minutes: Double(minutes))) de focus aujourd'hui.")
        }
        return facts
    }

    // MARK: — Suggestions déterministes (moteur de règles, zéro IA)

    /// Refus persistés par type — un refus ne revient pas le jour même,
    /// sans pénalité ni profilage.
    @Published var dismissedSuggestions: [String: String] = [:] { didSet { persist() } }

    var suggestions: [Suggestion] {
        let todayKey = DateFormatter.localizedString(from: .now, dateStyle: .short, timeStyle: .none)
        return SuggestionEngine.evaluate(
            tasks: tasks,
            focusHistory: focusHistory,
            paceRatio: personalPaceRatio,
            dayEndMinutes: dayStructure.endMinutes
        ).filter { dismissedSuggestions[$0.kind.rawValue] != todayKey }
    }

    func dismissSuggestion(_ suggestion: Suggestion) {
        dismissedSuggestions[suggestion.kind.rawValue] = DateFormatter.localizedString(from: .now, dateStyle: .short, timeStyle: .none)
    }

    // MARK: — Entrée de commande unique (phase 1, navigation repensée)

    enum CommandOutcome: Equatable {
        case ignored
        case focusStarted(objective: String)
        case taskCreated(title: String)
        case sentToConversation
    }

    /// Confirmation visible du routage — « aucune interprétation silencieuse » :
    /// l'utilisateur voit toujours comment sa demande a été comprise.
    @Published var commandConfirmation: String?

    /// Route une demande tapée dans le champ unique (Aujourd'hui ou ailleurs) :
    /// calcul exact → conversation mécanique, intention de focus → session lancée,
    /// tâche structurée → création confirmée, tout le reste → conversation Nomi.
    /// Les cas ambigus partent en conversation : créer une tâche par erreur serait
    /// pire que répondre en trop.
    func routeCommand(_ raw: String) -> CommandOutcome {
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return .ignored }
        let lowered = trimmed.lowercased()

        // Intention de focus explicite : « focus 25 minutes sur la fiche », « se concentrer »…
        let focusPrefixes = ["focus", "se concentrer", "concentration"]
        if focusPrefixes.contains(where: { lowered.hasPrefix($0) }) {
            var objective = trimmed
            for prefix in focusPrefixes where lowered.hasPrefix(prefix) {
                objective = String(trimmed.dropFirst(prefix.count))
            }
            objective = objective
                .replacingOccurrences(of: #"(?i)^\s*(sur|de|pendant|,|:)\s*"#, with: "", options: .regularExpression)
                .replacingOccurrences(of: #"(?i)\d+\s*(minutes|min|heures|h)\b"#, with: "", options: .regularExpression)
                .trimmingCharacters(in: .whitespacesAndNewlines)
            if objective.isEmpty, let top = openTasks.sorted(by: { $0.priority > $1.priority }).first {
                objective = top.title
            }
            startFocus(objective: objective)
            confirm("Focus lancé — « \(objective.isEmpty ? "focus libre" : objective) »")
            return .focusStarted(objective: objective)
        }

        // Expression de calcul directe — la réponse est mécanique dans la conversation,
        // sans jamais passer par le modèle ; une expression invalide y est refusée
        // honnêtement plutôt que confiée à l'IA.
        if CalcPipeline.verifyUserExpression(trimmed) != .notAnExpression {
            sendMessage(trimmed)
            NotificationCenter.default.post(name: .nomiOpenConversation, object: nil)
            return .sentToConversation
        }

        // Question explicite → conversation.
        let questionStarters = ["combien", "quand", "que ", "quoi", "qu'est-ce", "comment", "pourquoi", "est-ce", "qui ", "quel", "quelle", "où"]
        let isQuestion = trimmed.hasSuffix("?") || questionStarters.contains(where: { lowered.hasPrefix($0) })

        // Tâche structurée : le parseur reconnaît une échéance, une durée ou une priorité —
        // sans ces marqueurs, on ne crée rien (l'ambiguïté part en conversation).
        if !isQuestion {
            let parsed = TaskPhraseParser.parse(trimmed)
            let structured = parsed.dueDate != nil || parsed.estimateMinutes != nil || parsed.priority != .normal
            if structured {
                addTask(from: trimmed)
                confirm("Tâche créée — « \(parsed.title) »")
                return .taskCreated(title: parsed.title)
            }
        }

        sendMessage(trimmed)
        NotificationCenter.default.post(name: .nomiOpenConversation, object: nil)
        return .sentToConversation
    }

    private func confirm(_ message: String) {
        commandConfirmation = message
        Task { [weak self] in
            try? await Task.sleep(for: .seconds(4))
            await MainActor.run {
                if self?.commandConfirmation == message { self?.commandConfirmation = nil }
            }
        }
    }

    func scheduleEndOfDayRecap() {
        guard focusSession == nil else { return }
        TaskReminders.scheduleEndOfDayRecap(openCount: openTasks.count, dayEndMinutes: dayStructure.endMinutes)
    }

    /// Pendant un focus, aucun rappel n'est planifié — la fin de session
    /// resynchronise tout (cf. finishFocus). La tâche reste la source de vérité.
    private func syncReminder(for task: WorkTask) {
        guard focusSession == nil else { return }
        TaskReminders.sync(task, dayStartMinutes: dayStructure.startMinutes)
    }

    func moveTask(_ task: WorkTask, to column: WorkColumn) {
        guard let index = tasks.firstIndex(where: { $0.id == task.id }) else { return }
        let wasDone = tasks[index].column == .done
        tasks[index].column = column
        if column == .done {
            if !wasDone {
                tasks[index].completedAt = .now
                runEventRoutines(.taskDone)
            }
        } else {
            tasks[index].completedAt = nil
        }
        syncReminder(for: tasks[index])
    }

    func updateTask(_ task: WorkTask) {
        guard let index = tasks.firstIndex(where: { $0.id == task.id }) else { return }
        tasks[index] = task
        syncReminder(for: task)
    }

    func deleteTask(_ task: WorkTask) {
        tasks.removeAll { $0.id == task.id }
        TaskReminders.cancel(task)
    }

    func splitTask(_ task: WorkTask) {
        guard let index = tasks.firstIndex(where: { $0.id == task.id }) else { return }
        tasks[index].notes += "\nDécoupé manuellement dans le prototype."
        let first = WorkTask(title: "\(task.title) — étape 1", priority: task.priority, dueDate: task.dueDate, estimateMinutes: max(10, (task.estimateMinutes ?? 30) / 2), origin: task.origin)
        let second = WorkTask(title: "\(task.title) — étape 2", priority: task.priority, estimateMinutes: max(10, (task.estimateMinutes ?? 30) / 2), origin: task.origin)
        tasks.insert(contentsOf: [first, second], at: index + 1)
    }

    func startFocus(objective: String) {
        guard focusSession == nil else { return }
        focusSession = FocusSession(objective: objective.isEmpty ? "Focus sans objectif" : objective)
        TaskReminders.silenceAll()
    }

    /// Plafond de sécurité : un focus oublié ne court pas indéfiniment — au-delà
    /// de douze heures actives, il est terminé honnêtement avec la raison consignée.
    static let focusHardCapSeconds: TimeInterval = 12 * 3600

    func enforceFocusCap(now: Date = .now) {
        guard let session = focusSession, session.status != .finished else { return }
        var active = now.timeIntervalSince(session.startedAt) - session.pausedSeconds
        if let pausedAt = session.pausedAt { active -= now.timeIntervalSince(pausedAt) }
        if active >= Self.focusHardCapSeconds {
            finishFocus(notes: "Terminé automatiquement après douze heures — un focus oublié ne fausse pas vos statistiques.")
        }
    }

    func pauseFocus() {
        guard focusSession?.status == .running else { return }
        focusSession?.pausedAt = .now
        focusSession?.status = .paused
    }

    func resumeFocus() {
        guard focusSession?.status == .paused else { return }
        if let pausedAt = focusSession?.pausedAt {
            focusSession?.pausedSeconds += Date().timeIntervalSince(pausedAt)
        }
        focusSession?.pausedAt = nil
        focusSession?.status = .running
    }

    func finishFocus(notes: String = "") {
        guard var session = focusSession else { return }
        if let pausedAt = session.pausedAt {
            session.pausedSeconds += Date().timeIntervalSince(pausedAt)
            session.pausedAt = nil
        }
        session.status = .finished
        session.endedAt = .now
        session.notes = notes
        focusHistory.insert(session, at: 0)
        focusSession = nil
        TaskReminders.syncAll(tasks, dayStartMinutes: dayStructure.startMinutes)
        runEventRoutines(.focusEnd)
    }

    func addRoutine(from phrase: String) {
        let cleaned = phrase.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !cleaned.isEmpty else { return }
        routines.insert(RoutinePhraseParser.parse(cleaned), at: 0)
    }

    private func runEventRoutines(_ trigger: RoutineTrigger) {
        for routine in routines where routine.enabled && routine.trigger == trigger {
            tasks.insert(WorkTask(title: routine.action, priority: .normal, dueDate: .now, origin: "routine"), at: 0)
        }
    }

    func updateRoutine(_ routine: NomiRoutine) {
        guard let index = routines.firstIndex(where: { $0.id == routine.id }) else { return }
        routines[index] = routine
    }

    func runRoutine(_ routine: NomiRoutine) {
        guard let index = routines.firstIndex(where: { $0.id == routine.id }) else { return }
        routines[index].lastRun = .now
        tasks.insert(WorkTask(title: routine.action, priority: .high, dueDate: .now, origin: "routine"), at: 0)
    }

    func snoozeRoutine(_ routine: NomiRoutine) {
        guard let index = routines.firstIndex(where: { $0.id == routine.id }) else { return }
        routines[index].snoozedUntil = Calendar.current.date(byAdding: .hour, value: 1, to: .now)
    }

    func skipRoutine(_ routine: NomiRoutine) {
        guard let index = routines.firstIndex(where: { $0.id == routine.id }) else { return }
        routines[index].lastRun = .now
    }

    func sendMessage(_ text: String) {
        guard var thread = activeThread else { return }
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty, !isGeneratingReply else { return }
        let priorMessages = thread.messages
        thread.messages.append(ChatMessage(role: .user, text: trimmed))
        if thread.title == "Nouvelle conversation" {
            thread.title = String(trimmed.prefix(42))
        }

        // Expression directe (`80*15/100` ou `… =`) : réponse entièrement mécanique,
        // recoupée noyau/vérificateur — jamais de passage par le modèle. Une expression
        // invalide est refusée avec sa raison mécanique plutôt que confiée à l'IA.
        switch CalcPipeline.verifyUserExpression(trimmed) {
        case .verified(let expression, let display, let certificate):
            let answer = "\(expression) = \(display)\n\nCalcul exact, vérifié deux fois sur cet appareil — sans IA."
            let verification = CalculationVerification(
                expression: expression,
                expected: nil,
                computed: nil,
                status: .verified,
                message: "expression directe — noyau et vérificateur indépendants d'accord, sans IA",
                certificate: certificate?.jsonString() ?? "")
            thread.messages.append(ChatMessage(role: .assistant, text: answer, verification: verification))
            replaceThread(thread)
            return
        case .rejected(let expression, let reason):
            let answer = "Calcul impossible — \(reason).\n\nAucune réponse n'a été générée par l'IA : ce qui ressemble à un calcul ne passe jamais par le modèle."
            let verification = CalculationVerification(
                expression: expression,
                expected: nil,
                computed: nil,
                status: .invalid,
                message: "expression directe refusée mécaniquement — \(reason)",
                certificate: nil)
            thread.messages.append(ChatMessage(role: .assistant, text: answer, verification: verification))
            replaceThread(thread)
            return
        case .notAnExpression:
            break
        }

        let assistantID = UUID()
        thread.messages.append(ChatMessage(id: assistantID, role: .assistant, text: "Gemma 4 prépare une réponse locale…"))
        replaceThread(thread)
        isGeneratingReply = true
        let threadID = thread.id
        let context = productivityContext()
        generationTask?.cancel()
        generationTask = Task { [weak self] in
            guard let self else { return }
            defer { self.isGeneratingReply = false }
            do {
                guard let modelURL = self.gemmaManager.selectedModelURL else {
                    throw GemmaAvailabilityError.modelNotInstalled
                }

                // Pipeline de calcul déterministe — deterministic_calculation_system.md :
                // la demande chiffrée passe d'abord par un plan JSON contraint ; les
                // chiffres sont calculés par le noyau exact, recoupés, puis composés
                // mécaniquement. Le texte libre du modèle ne porte jamais de résultat.
                let questionNumbers = CalcPipeline.extractNumbers(trimmed)
                var answered = false
                if trimmed.contains(where: { $0 >= "0" && $0 <= "9" }),
                   let planText = try? await self.gemmaRuntime.generateCalculationPlan(
                       userText: trimmed,
                       contextNumbers: questionNumbers.map { $0.displayFrench() }.joined(separator: ", "),
                       modelURL: modelURL) {
                    // Strate 1 — voie catalogue : le modèle a classé la demande dans un
                    // schéma formel. Calcul mécanique avec invariants et vérification
                    // inverse — statut « verified », le plus fort du système.
                    if let schemaPlan = CalcPipeline.parseSchemaPlan(planText),
                       CalcSchemas.catalog.contains(schemaPlan.schema),
                       let outcome = CalcPipeline.runSchema(schemaPlan, known: questionNumbers) {
                        var composed = schemaPlan.answer
                        var missing = false
                        for (key, value) in outcome.values {
                            composed = composed.replacingOccurrences(of: "{\(key)}", with: value.displayFrench())
                        }
                        if composed.contains("{") { missing = true }
                        if !missing, !composed.isEmpty {
                            let slotsList = schemaPlan.slots.sorted(by: { $0.key < $1.key })
                                .map { "\($0.key) = \($0.value.displayFrench())" }.joined(separator: ", ")
                            let certificate = CalcPipeline.certifySchema(outcome, slots: schemaPlan.slots)
                            let verification = CalculationVerification(
                                expression: "\(schemaPlan.schema)(\(slotsList))",
                                expected: nil, computed: nil, status: .verified,
                                message: "schéma du catalogue — invariants et vérification inverse exacts",
                                certificate: certificate.jsonString())
                            self.updateAssistantMessage(
                                composed + "\n\nLes nombres sont calculés et vérifiés sur cet appareil — le détail est dans la preuve ci-dessous ; seul le texte est de Gemma.",
                                id: assistantID, threadID: threadID)
                            self.setVerification(verification, id: assistantID, threadID: threadID)
                            answered = true
                        }
                    }
                    // Strate 4 — friction adaptative : un schéma du catalogue a été
                    // classé mais l'incertitude est mesurable (slots manquants,
                    // valeurs intraçables, invariants violés). La seule réponse honnête
                    // est une question composée mécaniquement — avant tout chiffre.
                    if !answered,
                       let schemaPlan = CalcPipeline.parseSchemaPlan(planText),
                       CalcSchemas.catalog.contains(schemaPlan.schema),
                       let friction = CalcPipeline.analyzeSchemaFriction(schemaPlan, known: questionNumbers) {
                        self.updateAssistantMessage(friction.question, id: assistantID, threadID: threadID)
                        answered = true
                    }
                    // Strate 5 — voie interprétée : hors catalogue, le calcul exact est
                    // possible mais la pertinence n'est pas garantie — marqué
                    // « interprété, à contrôler », jamais « vérifié ».
                    if !answered {
                        let plan = CalcPipeline.parsePlan(planText)
                        if plan.calculates {
                            let results = CalcPipeline.run(plan.steps, known: questionNumbers)
                            if !results.isEmpty, results.allSatisfy(\.verified),
                               let composed = CalcPipeline.compose(plan.answer, results: results) {
                                let certificate = CalcPipeline.certify(results, grounded: true)
                                let verification = CalculationVerification(
                                    expression: results.map(\.expression).joined(separator: "; "),
                                    expected: nil, computed: nil, status: .interpreted,
                                    message: "calcul exact hors catalogue — interprété, à contrôler",
                                    certificate: certificate.jsonString())
                                self.updateAssistantMessage(
                                    composed + "\n\nLes nombres sont exacts et recoupés sur cet appareil, mais ce calcul ne correspond à aucun cas vérifié — à contrôler avant de vous y fier.",
                                    id: assistantID, threadID: threadID)
                                self.setVerification(verification, id: assistantID, threadID: threadID)
                                answered = true
                            }
                            // Plan non ancré, désaccord de recoupement ou composition impossible :
                            // repli sur la génération libre, dont les chiffres seront masqués.
                        }
                    }
                }

                if !answered {
                    let answer = try await self.gemmaRuntime.generateResponse(
                        userText: trimmed,
                        history: priorMessages,
                        productivityContext: context,
                        modelURL: modelURL
                    ) { partial in
                        // Le flux lui-même est masqué : aucun nombre intraçable ne
                        // s'affiche, même transitoirement pendant la génération.
                        self.updateAssistantMessage(CalcPipeline.mask(partial, allowed: questionNumbers).text, id: assistantID, threadID: threadID, persistUpdate: false)
                    }
                    // Couche 1 — suppression : si Gemma a produit des nombres
                    // intraçables, la réponse entière est non fiable par construction.
                    // Couche 2 — filtre d'affirmations : une prétention de vérification
                    // ou d'exactitude sans certificat est refusée même sans chiffres.
                    // Dans les deux cas, rien du texte généré n'est affiché.
                    let masked = CalcPipeline.mask(answer, allowed: questionNumbers)
                    let finalText: String
                    if masked.hidden > 0 {
                        finalText = "Gemma a produit \(masked.hidden) nombre\(masked.hidden > 1 ? "s" : "") impossible\(masked.hidden > 1 ? "s" : "") à vérifier — sa réponse n'est pas affichée, car elle n'aurait pas été fiable.\n\nReformulez votre calcul comme une expression (ex. « 80*15/100 ») et je le calculerai exactement, sans IA."
                    } else if CalcPipeline.containsVerificationClaim(answer) {
                        finalText = "Gemma a prétendu vérifier un calcul — aucune vérification n'a eu lieu, et sa réponse n'est pas affichée.\n\nSeuls les calculs accompagnés d'un certificat sont vérifiés, mécaniquement, sur cet appareil."
                    } else {
                        finalText = answer
                    }
                    self.updateAssistantMessage(finalText, id: assistantID, threadID: threadID)
                }
            } catch {
                let explanation: String
                if let availability = error as? GemmaAvailabilityError {
                    explanation = availability.errorDescription ?? "Gemma 4 est indisponible."
                } else {
                    explanation = "Gemma 4 n'a pas pu produire de réponse sur cet appareil : \(error.localizedDescription)"
                }
                self.updateAssistantMessage(explanation, id: assistantID, threadID: threadID)
            }
        }
    }

    private func replaceThread(_ thread: ChatThread) {
        guard let index = threads.firstIndex(where: { $0.id == thread.id }) else { return }
        threads[index] = thread
        activeThreadID = thread.id
    }

    private func setVerification(_ verification: CalculationVerification, id: UUID, threadID: UUID) {
        guard let threadIndex = threads.firstIndex(where: { $0.id == threadID }),
              let messageIndex = threads[threadIndex].messages.firstIndex(where: { $0.id == id }) else { return }
        threads[threadIndex].messages[messageIndex].verification = verification
    }

    private func updateAssistantMessage(_ text: String, id: UUID, threadID: UUID, persistUpdate: Bool = true) {
        guard let threadIndex = threads.firstIndex(where: { $0.id == threadID }),
              let messageIndex = threads[threadIndex].messages.firstIndex(where: { $0.id == id }) else { return }
        if !persistUpdate { suppressPersistence = true }
        threads[threadIndex].messages[messageIndex].text = text
        suppressPersistence = false
    }

    private func productivityContext() -> String {
        let importantTasks = openTasks.prefix(5).map { task in
            "- \(task.title) [\(task.column.frenchTitle), priorité \(task.priority.frenchTitle)]"
        }.joined(separator: "\n")
        let routineNames = routines.filter(\.enabled).prefix(4).map(\.name).joined(separator: ", ")
        return "Tâches ouvertes:\n\(importantTasks.isEmpty ? "aucune" : importantTasks)\nRoutines actives: \(routineNames.isEmpty ? "aucune" : routineNames). Nomi peut conseiller mais ne modifie les données que lorsque l'utilisateur utilise explicitement les écrans prévus."
    }

    func newThread() {
        generationTask?.cancel()
        generationTask = nil
        let thread = ChatThread(title: "Nouvelle conversation")
        threads.insert(thread, at: 0)
        activeThreadID = thread.id
    }
}
