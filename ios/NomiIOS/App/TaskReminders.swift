import Foundation
import NomiCore
import UserNotifications

/// Rappels d'échéance — notifications strictement locales, planifiées sur
/// appareil, sans serveur ni IA. Une tâche avec échéance future non terminée
/// produit exactement un rappel à l'heure dite ; terminée ou supprimée, le
/// rappel est retiré. Rien d'autre n'est notifié — pas de démarchage.
@MainActor
enum TaskReminders {
    private static let center = UNUserNotificationCenter.current()
    private static var permissionRequested = false

    private static func identifier(for taskID: UUID) -> String {
        "nomi.task.\(taskID.uuidString)"
    }

    /// Demande l'autorisation une seule fois, au moment où un rappel serait
    /// réellement utile — jamais au premier lancement sans contexte.
    private static func ensurePermission() async -> Bool {
        let settings = await center.notificationSettings()
        switch settings.authorizationStatus {
        case .authorized, .provisional, .ephemeral:
            return true
        case .denied:
            return false
        case .notDetermined:
            guard !permissionRequested else { return false }
            permissionRequested = true
            return (try? await center.requestAuthorization(options: [.alert, .sound])) ?? false
        @unknown default:
            return false
        }
    }

    /// Replanifie le rappel d'une tâche : présent si échéance future et non
    /// terminée, absent sinon. Appelé à chaque mutation — la source de vérité
    /// reste la tâche, la notification n'est qu'un reflet. Une échéance sans
    /// heure précise (minuit par construction du parseur) est rappelée au
    /// début de la journée choisi dans les repères — jamais à minuit.
    static func sync(_ task: WorkTask, dayStartMinutes: Int) {
        let id = identifier(for: task.id)
        center.removePendingNotificationRequests(withIdentifiers: [id])
        guard task.column != .done, let due = task.dueDate else { return }

        let calendar = Calendar.current
        var fireDate = due
        if calendar.dateComponents([.minute], from: calendar.startOfDay(for: due), to: due).minute == 0 {
            fireDate = calendar.date(byAdding: .minute, value: dayStartMinutes, to: calendar.startOfDay(for: due)) ?? due
        }
        guard fireDate > .now else { return }

        Task {
            guard await ensurePermission() else { return }
            let content = UNMutableNotificationContent()
            content.title = "Échéance"
            content.body = task.title
            content.sound = .default
            let components = calendar.dateComponents([.year, .month, .day, .hour, .minute], from: fireDate)
            let trigger = UNCalendarNotificationTrigger(dateMatching: components, repeats: false)
            try? await center.add(UNNotificationRequest(identifier: id, content: content, trigger: trigger))
        }
    }

    static func cancel(_ task: WorkTask) {
        center.removePendingNotificationRequests(withIdentifiers: [identifier(for: task.id)])
    }

    /// Resynchronise tout au lancement — les notifications ne survivent pas
    /// toujours aux réinstallations, et les tâches ont pu changer.
    static func syncAll(_ tasks: [WorkTask], dayStartMinutes: Int) {
        for task in tasks { sync(task, dayStartMinutes: dayStartMinutes) }
    }

    /// Récapitulatif de fin de journée — une notification locale planifiée
    /// trente minutes avant la fin choisie dans les repères, seulement s'il
    /// reste des tâches ouvertes. Contenu calculé à la planification (à la
    /// dernière ouverture de l'app) — jamais d'IA, jamais de serveur.
    static func scheduleEndOfDayRecap(openCount: Int, dayEndMinutes: Int) {
        let id = "nomi.recap.endofday"
        center.removePendingNotificationRequests(withIdentifiers: [id])
        guard openCount > 0 else { return }
        let calendar = Calendar.current
        var components = calendar.dateComponents([.year, .month, .day], from: .now)
        components.hour = dayEndMinutes / 60
        components.minute = (dayEndMinutes % 60) - 30
        if (components.minute ?? 0) < 0 {
            components.hour = (components.hour ?? 1) - 1
            components.minute = (components.minute ?? 0) + 60
        }
        guard let fire = calendar.date(from: components), fire > .now else { return }

        Task {
            guard await ensurePermission() else { return }
            let content = UNMutableNotificationContent()
            content.title = "Fin de journée dans un moment"
            content.body = openCount == 1 ? "1 tâche reste ouverte — terminer, ou assumer le report." : "\(openCount) tâches restent ouvertes — terminer, ou assumer le report."
            let trigger = UNCalendarNotificationTrigger(dateMatching: calendar.dateComponents([.year, .month, .day, .hour, .minute], from: fire), repeats: false)
            try? await center.add(UNNotificationRequest(identifier: id, content: content, trigger: trigger))
        }
    }

    /// « Elle se tait quand il faut » — pendant un focus, aucun rappel ne
    /// sonne. Les rappels en attente sont retirés au démarrage et replanifiés
    /// à la fin ; ceux dont l'heure est passée pendant la session ne sonnent
    /// pas en rattrapage — la tâche reste visible comme en retard dans
    /// l'application, sans interruption.
    static func silenceAll() {
        center.getPendingNotificationRequests { requests in
            let ids = requests.map(\.identifier).filter { $0.hasPrefix("nomi.task.") }
            center.removePendingNotificationRequests(withIdentifiers: ids)
        }
    }
}
