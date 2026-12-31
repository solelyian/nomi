import SwiftUI
import NomiCore

/// Écran Aujourd'hui — production, langage « Clairière » validé sur maquette :
/// lumière filtrant du haut, orbe de présence, carte du moment à lisière dorée,
/// fil du jour vertical, chiffres mono. Toutes les données sont réelles.
struct HomeView: View {
    @EnvironmentObject private var state: AppState
    @Environment(\.verticalSizeClass) private var verticalSizeClass
    @Environment(\.horizontalSizeClass) private var horizontalSizeClass
    @State private var showRescueConfirmation = false
    @State private var rescueSummary = ""

    var body: some View {
        ScrollView {
            // iPad (taille régulière) : deux colonnes — le moment à gauche,
            // conseils et priorités à droite. iPhone (compact) : la colonne
            // unique historique, strictement inchangée.
            if horizontalSizeClass == .regular {
                HStack(alignment: .top, spacing: 24) {
                    VStack(alignment: .leading, spacing: 0) {
                        header
                        if state.stateCorrupted {
                            corruptionNotice.padding(.top, 14)
                        }
                        briefingRow.padding(.top, 10)
                        heroCard.padding(.top, 20)
                        if state.focusSession != nil {
                            focusSection.padding(.top, 14)
                        }
                        if let ready = state.readyRoutine {
                            readyRoutineCard(ready).padding(.top, 14)
                        }
                        if !todayFinishedSessions.isEmpty || focusMinutesToday > 0 {
                            statsRow.padding(.top, 18)
                        }
                        if let pace = state.personalPaceRatio {
                            HStack(spacing: 8) {
                                Image(systemName: "clock.arrow.2.circlepath")
                                    .font(.system(size: 11, weight: .semibold))
                                    .foregroundStyle(ClairiereTheme.ink3)
                                Text("Mesuré sur vos focus réels : vos tâches prennent plutôt \(ReadableNumbers.pace(pace)).")
                                    .font(.nomi(.footnote))
                                    .foregroundStyle(ClairiereTheme.ink2)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                            .padding(.top, 12)
                        }
                        if !upcomingItems.isEmpty {
                            ClairiereSectionLabel("Le fil du jour", trailing: Date.now.formatted(date: .omitted, time: .shortened))
                                .padding(.top, 26)
                                .padding(.bottom, 10)
                            dayStrip
                        }
                        Spacer(minLength: 20)
                    }
                    .frame(maxWidth: .infinity)
                    VStack(alignment: .leading, spacing: 0) {
                        ForEach(state.suggestions) { suggestion in
                            suggestionCard(suggestion).padding(.top, 14)
                        }
                        if rankedTasks.count > 1 {
                            ClairiereSectionLabel("Priorités", trailing: rankedTasks.count - 1 == 1 ? "1 autre" : "\(min(3, rankedTasks.count - 1)) autres")
                                .padding(.top, state.suggestions.isEmpty ? 14 : 26)
                                .padding(.bottom, 10)
                            priorityList
                        }
                        Spacer(minLength: 20)
                    }
                    .frame(width: 340)
                }
                .padding(.horizontal, 24)
                .padding(.top, 12)
                .padding(.bottom, 92)
            } else {
                VStack(alignment: .leading, spacing: 0) {
                    header
                    if state.stateCorrupted {
                        corruptionNotice.padding(.top, 14)
                    }
                    briefingRow.padding(.top, 10)
                    heroCard.padding(.top, 20)
                    if state.focusSession != nil {
                        focusSection.padding(.top, 14)
                    }
                    if let ready = state.readyRoutine {
                        readyRoutineCard(ready).padding(.top, 14)
                    }
                    ForEach(state.suggestions) { suggestion in
                        suggestionCard(suggestion).padding(.top, 14)
                    }
                    if !todayFinishedSessions.isEmpty || focusMinutesToday > 0 {
                        statsRow.padding(.top, 18)
                    }
                    if let pace = state.personalPaceRatio {
                        HStack(spacing: 8) {
                            Image(systemName: "clock.arrow.2.circlepath")
                                .font(.system(size: 11, weight: .semibold))
                                .foregroundStyle(ClairiereTheme.ink3)
                            Text("Mesuré sur vos focus réels : vos tâches prennent plutôt \(ReadableNumbers.pace(pace)).")
                                .font(.nomi(.footnote))
                                .foregroundStyle(ClairiereTheme.ink2)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                        .padding(.top, 12)
                    }
                    if !upcomingItems.isEmpty {
                        ClairiereSectionLabel("Le fil du jour", trailing: Date.now.formatted(date: .omitted, time: .shortened))
                            .padding(.top, 26)
                            .padding(.bottom, 10)
                        dayList
                    }
                    if rankedTasks.count > 1 {
                        ClairiereSectionLabel("Priorités", trailing: rankedTasks.count - 1 == 1 ? "1 autre" : "\(min(3, rankedTasks.count - 1)) autres")
                            .padding(.top, 26)
                            .padding(.bottom, 10)
                        priorityList
                    }
                    Spacer(minLength: 20)
                }
                .padding(.horizontal, 20)
                .padding(.top, 12)
                .padding(.bottom, 92)
            }
        }
        .scrollIndicators(.hidden)
        .clairiereScreenBackground()
        .safeAreaInset(edge: .bottom, spacing: 0) {
            commandInput
        }
        .confirmationDialog("Sauver ma journée ?", isPresented: $showRescueConfirmation, titleVisibility: .visible) {
            Button("Reporter les tâches normales", role: .destructive) {
                rescueSummary = state.rescueDay()
            }
            Button("Annuler", role: .cancel) {}
        } message: {
            Text("Les tâches normales sont reportées à demain ; les priorités hautes restent visibles.")
        }
    }

    // MARK: — Données

    private var greeting: String {
        let hour = Calendar.current.component(.hour, from: .now)
        if hour < 12 { return "Bonjour" }
        if hour < 18 { return "Bel après-midi" }
        return "Bonsoir"
    }

    private var rankedTasks: [WorkTask] {
        state.openTasks.sorted(by: { $0.priority > $1.priority })
    }

    private var summaryLine: String {
        switch state.openTasks.count {
        case 0: return "Aucune tâche ouverte — la journée est à vous."
        case 1: return "1 tâche ouverte."
        default: return "\(state.openTasks.count) tâches ouvertes."
        }
    }

    private var todayFinishedSessions: [FocusSession] {
        state.focusHistory.filter { session in
            guard let endedAt = session.endedAt else { return false }
            return Calendar.current.isDateInToday(endedAt)
        }
    }

    private var focusMinutesToday: Int {
        let seconds = todayFinishedSessions.reduce(0.0) { total, session in
            guard let endedAt = session.endedAt else { return total }
            return total + max(0, endedAt.timeIntervalSince(session.startedAt) - session.pausedSeconds)
        }
        return Int(seconds / 60)
    }

    private struct DayItem: Identifiable {
        let id = UUID()
        let start: Date
        let end: Date
        let title: String
        let detail: String
        let kind: Kind
        enum Kind { case task, meeting, pause }
    }

    private var upcomingItems: [DayItem] {
        let calendar = Calendar.current
        return state.agenda
            .filter { calendar.isDateInToday($0.start) }
            .sorted { $0.start < $1.start }
            .map { event in
                DayItem(
                    start: event.start,
                    end: event.end,
                    title: event.title,
                    detail: {
                    let range = "\(event.start.formatted(date: .omitted, time: .shortened)) – \(event.end.formatted(date: .omitted, time: .shortened))"
                    return event.location.map { "\(range) · \($0)" } ?? range
                }(),
                    kind: .meeting
                )
            }
    }

    // MARK: — En-tête

    private var header: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .center) {
                VStack(alignment: .leading, spacing: 5) {
                    Text(Date.now.formatted(date: .complete, time: .omitted).uppercased())
                        .font(.nomi(.footnote, weight: .bold))
                        .tracking(1.4)
                        .foregroundStyle(ClairiereTheme.ink3)
                    Text(greeting)
                        .font(.nomi(.largeTitle, weight: .bold))
                        .tracking(-0.8)
                        .foregroundStyle(ClairiereTheme.ink)
                }
                Spacer()
                NavigationLink(value: NomiDetailDestination.settings) {
                    Image(systemName: "gearshape")
                        .font(.system(size: 14, weight: .semibold))
                        .foregroundStyle(ClairiereTheme.ink2)
                        .frame(width: 34, height: 34)
                        .background(ClairiereTheme.surface.opacity(0.9), in: Circle())
                        .overlay(Circle().stroke(ClairiereTheme.line, lineWidth: 0.8))
                }
                .buttonStyle(.plain)
                .accessibilityLabel("Réglages")
                NomiOrb(size: 34)
            }
            Text(summaryLine)
                .font(.nomi(.subheadline))
                .foregroundStyle(ClairiereTheme.ink2)
        }
    }

    // MARK: — Carte du moment

    @State private var showBriefing = false

    /// Le briefing est un geste — jamais une interruption. Les faits sont
    /// calculés ; si Gemma est installé, il peut les rédiger en phrases.
    private var briefingRow: some View {
        Button {
            showBriefing = true
        } label: {
            Label("Briefing de la journée", systemImage: "sun.horizon")
                .font(.nomi(.caption, weight: .semibold))
                .foregroundStyle(ClairiereTheme.ink2)
                .padding(.horizontal, 12)
                .padding(.vertical, 7)
                .background(ClairiereTheme.surface, in: Capsule())
                .overlay(Capsule().stroke(ClairiereTheme.line.opacity(0.7), lineWidth: 0.7))
        }
        .buttonStyle(.plain)
        .sheet(isPresented: $showBriefing) {
            BriefingSheet()
                .environmentObject(state)
        }
    }

    /// Suggestion déterministe — toujours accompagnée de sa raison,
    /// toujours refusable sans conséquence. Aucune n'agit seule.
    private func suggestionCard(_ suggestion: Suggestion) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(alignment: .top) {
                Image(systemName: "lightbulb")
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(ClairiereTheme.lumiere)
                    .padding(.top, 2)
                VStack(alignment: .leading, spacing: 3) {
                    Text(suggestion.title)
                        .font(.nomi(.subheadline, weight: .semibold))
                        .foregroundStyle(ClairiereTheme.ink)
                        .fixedSize(horizontal: false, vertical: true)
                    Text(suggestion.detail)
                        .font(.nomi(.footnote))
                        .foregroundStyle(ClairiereTheme.ink2)
                        .fixedSize(horizontal: false, vertical: true)
                }
                Spacer(minLength: 6)
                Button {
                    withAnimation { state.dismissSuggestion(suggestion) }
                } label: {
                    Image(systemName: "xmark")
                        .font(.system(size: 10, weight: .bold))
                        .foregroundStyle(ClairiereTheme.ink3)
                        .frame(width: 24, height: 24)
                }
                .buttonStyle(.plain)
                .accessibilityLabel("Ignorer cette suggestion")
            }
            HStack(spacing: 8) {
                if let taskTitle = suggestion.taskTitle {
                    Button {
                        state.startFocus(objective: taskTitle)
                    } label: {
                        Label("Lancer le focus", systemImage: "play.fill")
                            .font(.nomi(.caption, weight: .semibold))
                            .foregroundStyle(.white)
                            .padding(.horizontal, 12)
                            .padding(.vertical, 7)
                            .background(ClairiereTheme.braise, in: Capsule())
                    }
                    .buttonStyle(.plain)
                    .disabled(state.focusSession != nil)
                }
                Spacer()
                Text(suggestion.reason)
                    .font(.nomi(.caption2))
                    .foregroundStyle(ClairiereTheme.ink3)
                    .multilineTextAlignment(.trailing)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .padding(14)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(ClairiereTheme.surface, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).stroke(ClairiereTheme.lumiere.opacity(0.35), lineWidth: 0.8))
    }

    private var heroCard: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 7) {
                Circle().fill(ClairiereTheme.braise).frame(width: 8, height: 8)
                Text(rankedTasks.isEmpty ? "Rien de prévu" : "Prochaine action")
                    .font(.nomi(.footnote, weight: .bold))
                    .tracking(1.2)
                    .textCase(.uppercase)
                    .foregroundStyle(ClairiereTheme.braise)
            }
            if let task = rankedTasks.first {
                Text(task.title)
                    .font(.nomi(.title2, weight: .bold))
                    .tracking(-0.4)
                    .foregroundStyle(ClairiereTheme.ink)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.top, 10)
                Text("Priorité \(task.priority.frenchTitle.lowercased()) · \(task.estimateMinutes.map { state.renderDuration(minutes: Double($0)) } ?? "durée libre")")
                    .font(.nomi(.subheadline))
                    .foregroundStyle(ClairiereTheme.ink2)
                    .padding(.top, 3)

                VStack(spacing: 10) {
                    if state.focusSession == nil {
                        Button {
                            state.startFocus(objective: task.title)
                        } label: {
                            Label(task.estimateMinutes.map { "Commencer le focus · \(state.renderDuration(minutes: Double($0)))" } ?? "Commencer le focus", systemImage: "play.fill")
                                .frame(maxWidth: .infinity)
                        }
                        .buttonStyle(.clairierePrimary)
                    }
                    HStack(spacing: 10) {
                        Button("Terminer") { state.moveTask(task, to: .done) }
                            .buttonStyle(.clairiereSecondary)
                        Button("Sauver") { showRescueConfirmation = true }
                            .buttonStyle(.clairiereGhost)
                    }
                }
                .padding(.top, 18)

                if !rescueSummary.isEmpty {
                    Text(rescueSummary)
                        .font(.nomi(.footnote))
                        .foregroundStyle(ClairiereTheme.ink2)
                        .padding(.top, 10)
                }
            } else {
                Text("Aucune tâche ouverte")
                    .font(.nomi(.title3, weight: .bold))
                    .foregroundStyle(ClairiereTheme.ink)
                    .padding(.top, 10)
                Text("Demandez à Nomi ou ajoutez une tâche depuis le tableau pour commencer.")
                    .font(.nomi(.subheadline))
                    .foregroundStyle(ClairiereTheme.ink2)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.top, 3)
            }
        }
        .padding(22)
        .frame(maxWidth: .infinity, alignment: .leading)
        .clairiereCard()
        .overlay(alignment: .top) {
            LumiereEdge().clipShape(RoundedRectangle(cornerRadius: ClairiereTheme.cardRadius, style: .continuous))
        }
        .accessibilityElement(children: .contain)
    }

    // MARK: — Chiffres

    private var statsRow: some View {
        HStack(spacing: 10) {
            statTile(value: "\(todayFinishedSessions.count)", label: todayFinishedSessions.count == 1 ? "focus terminé" : "focus terminés")
            statTile(value: state.renderDuration(minutes: Double(focusMinutesToday)), label: "concentré")
            statTile(value: "\(state.openTasks.count)", label: "à faire", hot: state.openTasks.count > 5)
        }
    }

    private func statTile(value: String, label: String, hot: Bool = false) -> some View {
        VStack(spacing: 3) {
            Text(value)
                .font(.nomi(.title3, weight: .bold))
                .monospacedDigit()
                .foregroundStyle(hot ? ClairiereTheme.braise : ClairiereTheme.ink)
            Text(label)
                .font(.nomi(.caption))
                .foregroundStyle(ClairiereTheme.ink3)
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 13)
        .clairiereCard()
    }

    // MARK: — Fil du jour

    private var dayList: some View {
        VStack(spacing: 0) {
            ForEach(Array(upcomingItems.enumerated()), id: \.element.id) { index, item in
                if index > 0 {
                    Divider().overlay(ClairiereTheme.line).padding(.leading, 84)
                }
                dayRow(item)
            }
        }
        .clairiereCard()
    }

    /// Frise horaire du jour — iPad uniquement. La journée entière tient
    /// en largeur ; le moment présent est marqué en braise. Mêmes données
    /// réelles que la liste verticale de l'iPhone, autre disposition.
    private var dayStrip: some View {
        HStack(spacing: 10) {
            ForEach(upcomingItems) { item in
                let state2 = dayState(item)
                VStack(alignment: .leading, spacing: 3) {
                    Text(state2 == .current ? "MAINTENANT" : (state.numberMode == .figures ? item.start.formatted(date: .omitted, time: .shortened) : state.renderClock(item.start)))
                        .font(.nomi(.caption2, weight: .bold))
                        .tracking(0.5)
                        .foregroundStyle(state2 == .current ? ClairiereTheme.braise : ClairiereTheme.ink3)
                    Text(item.title)
                        .font(.nomi(.caption, weight: .semibold))
                        .foregroundStyle(state2 == .past ? ClairiereTheme.ink3 : ClairiereTheme.ink)
                        .lineLimit(1)
                }
                .padding(.leading, 10)
                .padding(.vertical, 5)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(state2 == .current ? ClairiereTheme.braiseSoft.opacity(0.5) : .clear)
                .overlay(alignment: .leading) {
                    Rectangle()
                        .fill(state2 == .current ? ClairiereTheme.braise : ClairiereTheme.line)
                        .frame(width: 3)
                }
                .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                .opacity(state2 == .past ? 0.55 : 1)
            }
        }
        .padding(12)
        .clairiereCard()
    }

    private func dayState(_ item: DayItem) -> DayRowState {
        if item.end < .now { return .past }
        if item.start <= .now && item.end >= .now { return .current }
        return .upcoming
    }

    private enum DayRowState { case past, current, upcoming }

    private func dayRow(_ item: DayItem) -> some View {
        let rowState = dayState(item)
        return HStack(alignment: .top, spacing: 13) {
            Text(state.numberMode == .figures ? item.start.formatted(date: .omitted, time: .shortened) : state.renderClock(item.start))
                .font(.nomi(.footnote))
                .monospacedDigit()
                .foregroundStyle(ClairiereTheme.ink3)
                .frame(width: state.numberMode == .figures ? 46 : 88, alignment: .trailing)
                .padding(.top, 2)
            RoundedRectangle(cornerRadius: 2)
                .fill(item.kind == .task ? ClairiereTheme.braise : item.kind == .meeting ? ClairiereTheme.meetInk : ClairiereTheme.mousse)
                .frame(width: 4)
                .padding(.vertical, 2)
            VStack(alignment: .leading, spacing: 1) {
                HStack(alignment: .firstTextBaseline, spacing: 7) {
                    Text(item.title)
                        .font(.nomi(.subheadline, weight: .semibold))
                        .foregroundStyle(ClairiereTheme.ink)
                        .lineLimit(1)
                    if rowState == .current {
                        Text("· maintenant")
                            .font(.nomi(.caption, weight: .bold))
                            .foregroundStyle(ClairiereTheme.braise)
                    }
                }
                Text(item.detail)
                    .font(.nomi(.footnote))
                    .foregroundStyle(ClairiereTheme.ink3)
                    .lineLimit(1)
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 18)
        .padding(.vertical, 12)
        .opacity(rowState == .past ? 0.5 : 1)
        .background {
            if rowState == .current {
                LinearGradient(colors: [ClairiereTheme.lumiereSoft.opacity(0.22), .clear], startPoint: .leading, endPoint: .trailing)
            }
        }
    }

    // MARK: — Priorités

    private var priorityList: some View {
        VStack(spacing: 0) {
            ForEach(Array(rankedTasks.dropFirst().prefix(3).enumerated()), id: \.element.id) { index, task in
                if index > 0 {
                    Divider().overlay(ClairiereTheme.line).padding(.leading, 54)
                }
                HomeTaskRow(task: task) {
                    state.moveTask(task, to: .done)
                }
            }
        }
        .clairiereCard()
    }

    // MARK: — Focus actif

    private var focusSection: some View {
        VStack(alignment: .leading, spacing: 10) {
            ClairiereSectionLabel("Focus actif", trailing: state.focusSession?.status.frenchTitle ?? "inactif")
            if let session = state.focusSession {
                TimelineView(.periodic(from: .now, by: 1)) { context in
                    HStack(spacing: 13) {
                        VStack(alignment: .leading, spacing: 5) {
                            Text(duration(session, at: context.date))
                                .font(.nomi(.title2, weight: .bold))
                                .monospacedDigit()
                                .foregroundStyle(ClairiereTheme.ink)
                            Text(session.objective)
                                .font(.nomi(.footnote))
                                .foregroundStyle(ClairiereTheme.ink2)
                                .lineLimit(1)
                        }
                        Spacer()
                        Button {
                            session.status == .running ? state.pauseFocus() : state.resumeFocus()
                        } label: {
                            Image(systemName: session.status == .running ? "pause.fill" : "play.fill")
                                .font(.system(size: 16, weight: .semibold))
                                .foregroundStyle(ClairiereTheme.ink)
                                .frame(width: 50, height: 50)
                                .background(ClairiereTheme.surface2, in: Circle())
                                .overlay(Circle().stroke(ClairiereTheme.line, lineWidth: 1))
                        }
                        .buttonStyle(.plain)
                        NavigationLink(value: NomiDetailDestination.focus) {
                            Image(systemName: "chevron.right")
                                .font(.system(size: 13, weight: .bold))
                                .foregroundStyle(ClairiereTheme.ink3)
                                .frame(width: 34, height: 50)
                                .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        .accessibilityLabel("Ouvrir l'écran focus")
                    }
                    .padding(.horizontal, 18)
                    .padding(.vertical, 14)
                    .clairiereCard()
                }
            }
        }
    }

    // MARK: — Routine prête (aucune exécution silencieuse)

    private func readyRoutineCard(_ routine: NomiRoutine) -> some View {
        VStack(alignment: .leading, spacing: 9) {
            Text("Routine prête")
                .font(.nomi(.footnote, weight: .bold))
                .tracking(1.2)
                .textCase(.uppercase)
                .foregroundStyle(ClairiereTheme.ambre)
            Text(routine.name)
                .font(.nomi(.subheadline, weight: .bold))
                .foregroundStyle(ClairiereTheme.ink)
            Text("Aucune exécution silencieuse — à vous de choisir.")
                .font(.nomi(.caption))
                .foregroundStyle(ClairiereTheme.ink2)
            HStack(spacing: 9) {
                Button("Exécuter") { state.runRoutine(routine) }
                    .buttonStyle(.clairiereSecondary)
                Button("Plus tard") { state.snoozeRoutine(routine) }
                    .buttonStyle(.clairiereGhost)
                Button("Ignorer") { state.skipRoutine(routine) }
                    .buttonStyle(.clairiereGhost)
            }
        }
        .padding(16)
        .frame(maxWidth: .infinity, alignment: .leading)
        .clairiereCard()
    }

    // MARK: — Commande flottante

    @State private var commandText = ""

    private var commandInput: some View {
        VStack(spacing: 7) {
            if let confirmation = state.commandConfirmation {
                Text(confirmation)
                    .font(.nomi(.footnote, weight: .semibold))
                    .foregroundStyle(ClairiereTheme.mousse)
                    .padding(.horizontal, 14)
                    .padding(.vertical, 7)
                    .background(.regularMaterial, in: Capsule())
                    .overlay(Capsule().strokeBorder(ClairiereTheme.mousse.opacity(0.35), lineWidth: 1))
                    .transition(.move(edge: .bottom).combined(with: .opacity))
            }
            HStack(spacing: 11) {
                TextField("Créer, chercher ou demander…", text: $commandText)
                    .textFieldStyle(.plain)
                    .font(.nomi(.body))
                    .foregroundStyle(ClairiereTheme.ink)
                    .submitLabel(.go)
                    .onSubmit {
                        let outcome = state.routeCommand(commandText)
                        if outcome != .ignored { commandText = "" }
                    }
                if !commandText.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                    Button {
                        let outcome = state.routeCommand(commandText)
                        if outcome != .ignored { commandText = "" }
                    } label: {
                        ZStack {
                            Circle().fill(ClairiereTheme.braise).frame(width: 40, height: 40)
                            Image(systemName: "arrow.up")
                                .font(.system(size: 15, weight: .bold))
                                .foregroundStyle(Color.dynamic(light: "FDFAF5", dark: "2A1D16"))
                        }
                    }
                    .buttonStyle(.plain)
                    .accessibilityLabel("Envoyer")
                }
            }
            .padding(.leading, 18)
            .padding(.trailing, 7)
            .padding(.vertical, 7)
        }
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 26, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 26, style: .continuous).strokeBorder(ClairiereTheme.line, lineWidth: 1))
        .shadow(color: Color(red: 0.3, green: 0.25, blue: 0.15).opacity(0.1), radius: 10, y: 4)
        .padding(.horizontal, 16)
        .padding(.bottom, 6)
        .animation(.spring(response: 0.3, dampingFraction: 0.85), value: state.commandConfirmation)
        .accessibilityHint("Crée une tâche, lance un focus ou pose une question à Nomi")
    }

    private var corruptionNotice: some View {
        HStack(alignment: .top, spacing: 9) {
            Image(systemName: "exclamationmark.triangle")
                .font(.system(size: 12, weight: .semibold))
                .foregroundStyle(NomiTheme.accent)
            VStack(alignment: .leading, spacing: 2) {
                Text("Vos données n'ont pas pu être relues")
                    .font(.nomi(.caption, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink)
                Text("Le fichier d'état était illisible. Il a été conservé tel quel — l'application repart vide plutôt que de prétendre que tout va bien. Contactez le support si cela se reproduit.")
                    .font(.nomi(.caption2))
                    .foregroundStyle(NomiTheme.ink2)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .padding(11)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(NomiTheme.accent.opacity(0.08), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).stroke(NomiTheme.accent.opacity(0.35), lineWidth: 0.8))
    }

    private func duration(_ session: FocusSession, at date: Date) -> String {
        let activePause = session.status == .paused ? date.timeIntervalSince(session.pausedAt ?? date) : 0
        let seconds = max(0, Int(date.timeIntervalSince(session.startedAt) - session.pausedSeconds - activePause))
        if seconds < 3600 { return String(format: "%02d:%02d", seconds / 60, seconds % 60) }
        return String(format: "%02d:%02d:%02d", seconds / 3600, seconds % 3600 / 60, seconds % 60)
    }
}

private struct HomeTaskRow: View {
    @Environment(\.dynamicTypeSize) private var dynamicTypeSize
    let task: WorkTask
    let complete: () -> Void

    var body: some View {
        HStack(spacing: 11) {
            Button(action: complete) {
                Circle()
                    .strokeBorder(task.priority >= .high ? ClairiereTheme.braise : ClairiereTheme.ink3, lineWidth: 1.5)
                    .frame(width: 22, height: 22)
            }
            .buttonStyle(.plain)
            .accessibilityLabel("Terminer \(task.title)")
            VStack(alignment: .leading, spacing: 2) {
                Text(task.title)
                    .font(.nomi(.subheadline, weight: .semibold))
                    .foregroundStyle(ClairiereTheme.ink)
                    .lineLimit(dynamicTypeSize.isAccessibilitySize ? 2 : 1)
                    .fixedSize(horizontal: false, vertical: true)
                Text(task.estimateMinutes.map { "\($0) min" } ?? "Durée libre")
                    .font(.nomi(.caption))
                    .foregroundStyle(ClairiereTheme.ink3)
                    .lineLimit(1)
            }
            Spacer(minLength: 8)
            Text(task.priority >= .high ? "P1" : "P2")
                .font(.caption.monospaced().weight(task.priority >= .high ? .bold : .regular))
                .foregroundStyle(task.priority >= .high ? ClairiereTheme.braise : ClairiereTheme.ink3)
        }
        .padding(.horizontal, 18)
        .frame(minHeight: 52)
    }
}
