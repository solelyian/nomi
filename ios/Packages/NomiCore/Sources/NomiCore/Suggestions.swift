import Foundation

/// Une suggestion déterministe : produite par une règle explicite, jamais
/// par l'IA. `reason` cite la donnée qui la justifie — la transparence est
/// la condition de confiance, et le refus (`dismiss`) n'est jamais retenu
/// contre l'utilisateur.
public struct Suggestion: Identifiable, Equatable, Codable, Sendable {
    public enum Kind: String, Codable, Sendable {
        case deadlineNear      // échéance proche, rien de planifié
        case overdue           // tâches en retard
        case groupableFocus    // plusieurs petites tâches — focus groupé ?
        case paceMeasured      // rythme mesuré différent des estimations
        case endOfDayReview    // fin de journée — bilan non terminé
        case overload          // la journée ne contient pas ce qui est prévu
        case split             // grosse tâche à découper
    }
    public var id: Kind { kind }
    public let kind: Kind
    public let title: String
    public let detail: String
    public let reason: String
    /// Titre de la tâche concernée quand la suggestion en vise une — le bouton
    /// d'action peut alors lancer un focus directement dessus.
    public let taskTitle: String?

    public init(kind: Kind, title: String, detail: String, reason: String, taskTitle: String? = nil) {
        self.kind = kind
        self.title = title
        self.detail = detail
        self.reason = reason
        self.taskTitle = taskTitle
    }
}

/// Moteur de règles — zéro IA, zéro coût d'inférence, mêmes entrées = mêmes
/// sorties. Chaque règle est indépendante et testable. Une règle qui n'a pas
/// de donnée ne produit rien plutôt que d'inventer.
public enum SuggestionEngine {

    public static func evaluate(
        tasks: [WorkTask],
        focusHistory: [FocusSession],
        paceRatio: Double?,
        dayEndMinutes: Int,
        now: Date = .now,
        calendar: Calendar = .current
    ) -> [Suggestion] {
        var out: [Suggestion] = []
        let open = tasks.filter { $0.column != .done }

        // R1 — échéance proche (aujourd'hui ou demain) sans focus en cours sur elle.
        for task in open {
            guard let due = task.dueDate else { continue }
            let dayEnd = calendar.date(byAdding: .day, value: 2, to: calendar.startOfDay(for: now))!
            if due < dayEnd && due >= calendar.startOfDay(for: now) {
                let when = calendar.isDateInToday(due) ? "aujourd'hui" : "demain"
                out.append(Suggestion(
                    kind: .deadlineNear,
                    title: "« \(task.title) » est pour \(when)",
                    detail: "Un focus court maintenant la terminerait sans stress.",
                    reason: "Échéance \(when) — aucune session ne la couvre encore.",
                    taskTitle: task.title))
                break // une seule — la plus urgente, pas une pile
            }
        }

        // R2 — retard.
        let overdue = open.filter { ($0.dueDate ?? .distantFuture) < calendar.startOfDay(for: now) }
        if !overdue.isEmpty {
            let names = overdue.prefix(2).map { "« \($0.title) »" }.joined(separator: ", ")
            out.append(Suggestion(
                kind: .overdue,
                title: overdue.count == 1 ? "1 tâche en retard" : "\(overdue.count) tâches en retard",
                detail: "\(names)\(overdue.count > 2 ? "…" : "") — terminer, replanifier ou abandonner honnêtement.",
                reason: "Échéance dépassée — rien n'est caché, rien n'est amplifié."))
        }

        // R3 — petites tâches groupables (≥ 3 estimations courtes).
        let small = open.filter { ($0.estimateMinutes ?? 60) <= 30 }
        if small.count >= 3 {
            out.append(Suggestion(
                kind: .groupableFocus,
                title: "\(small.count) petites tâches pourraient former un seul focus",
                detail: "Les enchaîner évite les ruptures — un focus groupé d'un moment moyen.",
                reason: "\(small.count) tâches estimées à 30 minutes ou moins."))
        }

        // R4 — rythme mesuré qui diffère franchement des estimations.
        if let paceRatio, paceRatio > 1.3 {
            out.append(Suggestion(
                kind: .paceMeasured,
                title: "Vos estimations semblent optimistes",
                detail: "Prévoir un peu plus large réduit la pression — vos mesures le montrent.",
                reason: "Rythme mesuré sur vos focus réels : \(ReadableNumbers.pace(paceRatio))."))
        }

        // R5 — fin de journée approche avec des tâches ouvertes.
        var endComponents = calendar.dateComponents([.year, .month, .day], from: now)
        endComponents.hour = dayEndMinutes / 60
        endComponents.minute = dayEndMinutes % 60
        let endOfDay = calendar.date(from: endComponents)
        if let endOfDay {
            let minutesLeft = endOfDay.timeIntervalSince(now) / 60
            if minutesLeft > 0 && minutesLeft <= 120 && !open.isEmpty {
                out.append(Suggestion(
                    kind: .endOfDayReview,
                    title: open.count == 1 ? "1 tâche reste ouverte avant la fin de journée" : "\(open.count) tâches restent ouvertes avant la fin de journée",
                    detail: "Choisir maintenant : un dernier focus, ou assumer le report à demain.",
                    reason: "Votre journée se termine dans \(ReadableNumbers.duration(minutes: minutesLeft, mode: .proportions))."))
            }
        }

        // R6 — surcharge : la journée restante ne contient pas ce qui est prévu.
        // Règle honnête : seules les estimations comptent, au rythme mesuré.
        if let endOfDay {
            let available = endOfDay.timeIntervalSince(now) / 60
            let pace = paceRatio ?? 1
            let planned = open
                .filter { task in
                    guard let due = task.dueDate else { return true }
                    return calendar.startOfDay(for: due) <= calendar.startOfDay(for: now)
                }
                .reduce(0.0) { $0 + Double($1.estimateMinutes ?? 30) * pace }
            if open.count > 1 && planned > available + 15 {
                let movable = open
                    .filter { ($0.dueDate.map { calendar.startOfDay(for: $0) > calendar.startOfDay(for: now) } ?? true) }
                    .max { ($0.estimateMinutes ?? 30) < ($1.estimateMinutes ?? 30) }
                let excess = planned - available
                out.append(Suggestion(
                    kind: .overload,
                    title: "La journée ne contient pas tout ce qui est prévu",
                    detail: movable.map { "Reporter « \($0.title) » à demain dégagerait le plus de temps." } ?? "Certaines tâches gagneraient à être reportées honnêtement.",
                    reason: "\(ReadableNumbers.duration(minutes: planned, mode: .proportions)) prévues pour \(ReadableNumbers.duration(minutes: max(available, 0), mode: .proportions)) disponibles — il manque \(ReadableNumbers.duration(minutes: excess, mode: .proportions)).",
                    taskTitle: movable?.title))
            }
        }

        // R7 — grosse tâche à découper (2 h ou plus en une seule estimation).
        for task in open where (task.estimateMinutes ?? 0) >= 120 {
            out.append(Suggestion(
                kind: .split,
                title: "« \(task.title) » mériterait d'être découpée",
                detail: "Deux heures ou plus d'un bloc se laissent difficilement — des étapes courtes se tiennent mieux.",
                reason: "Estimation de \(ReadableNumbers.duration(minutes: Double(task.estimateMinutes ?? 0), mode: .proportions)) sans découpage.",
                taskTitle: task.title))
            break
        }

        return out
    }
}
