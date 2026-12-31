import Foundation

/// Mode de lecture des nombres — le choix de l'utilisateur, jamais imposé.
/// Les chiffres restent disponibles : ce moteur ne change jamais une valeur,
/// il choisit comment elle est dite. Portage de la cartographie Windows
/// (Adaptation.cs / Readable) — français uniquement, comme le reste de l'app iOS.
public enum NumberMode: String, Codable, Sendable, CaseIterable {
    case words, proportions, figures

    public var frenchTitle: String {
        switch self {
        case .words: "En mots"
        case .proportions: "En proportions"
        case .figures: "En chiffres"
        }
    }
}

/// Structure de la journée — les repères personnels qui donnent sens
/// à « avant le déjeuner » ou « en fin de journée ».
public struct DayStructure: Codable, Sendable, Equatable {
    public var startMinutes: Int      // début de journée, minutes depuis minuit
    public var lunchStartMinutes: Int
    public var lunchEndMinutes: Int
    public var endMinutes: Int

    public static let `default` = DayStructure(startMinutes: 9 * 60, lunchStartMinutes: 12 * 60 + 30, lunchEndMinutes: 13 * 60 + 30, endMinutes: 18 * 60)

    public init(startMinutes: Int, lunchStartMinutes: Int, lunchEndMinutes: Int, endMinutes: Int) {
        self.startMinutes = startMinutes
        self.lunchStartMinutes = lunchStartMinutes
        self.lunchEndMinutes = lunchEndMinutes
        self.endMinutes = endMinutes
    }

    public var isValid: Bool {
        startMinutes < lunchStartMinutes && lunchStartMinutes < lunchEndMinutes && lunchEndMinutes < endMinutes
    }
}

public enum ReadableNumbers {

    // MARK: — Durées

    public static func figures(minutes: Double) -> String {
        let total = Int(max(0, minutes).rounded())
        if total < 60 { return "\(total) min" }
        if total % 60 == 0 { return "\(total / 60) h" }
        return "\(total / 60) h \(String(format: "%02d", total % 60))"
    }

    public static func duration(minutes: Double, mode: NumberMode) -> String {
        let value = max(0, minutes)
        switch mode {
        case .figures:
            return figures(minutes: value)
        case .proportions:
            if value < 8 { return "quelques minutes" }
            let quarters = max(1, Int((value / 15).rounded()))
            switch quarters {
            case 1: return "un quart d'heure"
            case 2: return "une demi-heure"
            case 3: return "trois quarts d'heure"
            case 4: return "une heure"
            case 5: return "une heure et quart"
            case 6: return "une heure et demie"
            case 7: return "presque deux heures"
            case 8: return "deux heures"
            case 9...11: return "près de trois heures"
            case 12...14: return "près de quatre heures"
            default: return "plus de quatre heures"
            }
        case .words:
            switch value {
            case ..<1: return "presque rien"
            case ...10: return "un tout petit moment"
            case ...25: return "un petit moment"
            case ...50: return "un moment moyen"
            case ...100: return "un long moment"
            case ...200: return "une demi-journée"
            default: return "l'essentiel d'une journée"
            }
        }
    }

    // MARK: — Fractions (remises, proportions)

    public static func fraction(_ ratio: Double) -> String {
        switch ratio {
        case ...0.02: return "quasiment rien"
        case ..<0.18: return "une petite part"
        case ..<0.29: return "environ un quart"
        case ..<0.42: return "environ un tiers"
        case ..<0.58: return "environ la moitié"
        case ..<0.71: return "environ deux tiers"
        case ..<0.86: return "environ trois quarts"
        case ..<0.98: return "presque tout"
        case ...1.02: return "la totalité"
        default: return "davantage que la totalité"
        }
    }

    // MARK: — Heures et repères de journée

    public static func clock(_ time: Date, now: Date, mode: NumberMode, day: DayStructure, calendar: Calendar = .current) -> String {
        if mode == .figures {
            let formatter = DateFormatter()
            formatter.locale = Locale(identifier: "fr-FR")
            formatter.dateFormat = "H'h'mm"
            return formatter.string(from: time)
        }
        let t = calendar.component(.hour, from: time) * 60 + calendar.component(.minute, from: time)
        if !calendar.isDate(time, inSameDayAs: now) {
            let part = t < day.lunchStartMinutes ? "dans la matinée" : t < day.endMinutes ? "dans l'après-midi" : "dans la soirée"
            if calendar.isDateInTomorrow(time) { return "demain \(part)" }
            if calendar.isDateInYesterday(time) { return "hier \(part)" }
            let formatter = DateFormatter()
            formatter.locale = Locale(identifier: "fr-FR")
            formatter.dateFormat = "EEEE"
            return time < now
                ? formatter.string(from: time).lowercased() + " dernier"
                : formatter.string(from: time).lowercased() + " \(part)"
        }
        if abs(time.timeIntervalSince(now)) <= 5 * 60 { return "maintenant" }
        if t < day.startMinutes { return "tôt le matin" }
        if t >= day.lunchStartMinutes && t < day.lunchEndMinutes { return "pendant le déjeuner" }
        if t > day.endMinutes {
            return t - day.endMinutes > 120 ? "tard dans la soirée" : "après la journée"
        }
        let morning = t < day.lunchStartMinutes
        let from = morning ? day.startMinutes : day.lunchEndMinutes
        let to = morning ? day.lunchStartMinutes : day.endMinutes
        let share = Double(t - from) / Double(max(1, to - from))
        if mode == .proportions {
            let step: String
            switch Int((share * 4).rounded()) {
            case 0: step = "au tout début"
            case 1: step = "au premier quart"
            case 2: step = "à la moitié"
            case 3: step = "aux trois quarts"
            default: step = "à la fin"
            }
            return "\(step) \(morning ? "de la matinée" : "de l'après-midi")"
        }
        if !morning && t - day.lunchEndMinutes <= 45 { return "juste après le déjeuner" }
        if morning && day.lunchStartMinutes - t <= 30 { return "juste avant le déjeuner" }
        if !morning && day.endMinutes - t <= 30 { return "en toute fin de journée" }
        let when = share < 0.34 ? "au début" : share < 0.67 ? "au milieu" : "vers la fin"
        return "\(when) \(morning ? "de la matinée" : "de l'après-midi")"
    }

    // MARK: — Rythme personnel (estimé vs réel)

    public static func pace(_ ratio: Double) -> String {
        switch ratio {
        case ..<0.85: return "plus vite que prévu"
        case ...1.15: return "dans les temps"
        case ...1.5: return "un peu plus longtemps que prévu"
        default: return "bien plus longtemps que prévu"
        }
    }
}
