import SwiftUI
import NomiCore

struct SettingsView: View {
    @EnvironmentObject private var state: AppState

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                header
                gemmaRow
                routinesRow
                privacyPanel
                adaptationPanel
                accessibilityPanel
                functionalStatePanel
            }
            .padding(.horizontal, 18)
            .padding(.top, 14)
            .nomiBottomContentInset()
        }
        .nomiScreenBackground()
        .nomiChildNavigation()
        .navigationTitle("")
        .sheet(isPresented: $editingAdaptation) {
            AdaptationSetupView {
                editingAdaptation = false
            }
            .environmentObject(state)
        }
    }

    private var header: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text("Réglages")
                .font(.nomi(.largeTitle, weight: .bold))
                .tracking(-0.7)
                .foregroundStyle(NomiTheme.ink)
            Text("Modèle local et confidentialité")
                .font(.nomi(.caption))
                .foregroundStyle(NomiTheme.ink2)
        }
    }

    private var gemmaRow: some View {
        NavigationLink(value: NomiDetailDestination.gemma) {
            HStack(spacing: 9) {
                Image(systemName: "cpu")
                    .font(.system(size: 12, weight: .medium))
                    .foregroundStyle(NomiTheme.accent)
                    .frame(width: 24, height: 24)
                    .background(NomiTheme.accentSoft, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
                VStack(alignment: .leading, spacing: 2) {
                    Text("Gemma 4 local")
                        .font(.nomi(.subheadline, weight: .medium))
                        .foregroundStyle(NomiTheme.ink)
                    Text(state.gemmaManager.state(for: state.gemmaManager.selectedModel).label)
                        .font(.nomi(.caption2))
                        .foregroundStyle(NomiTheme.ink3)
                        .lineLimit(1)
                }
                Spacer()
                Image(systemName: "chevron.right")
                    .font(.system(size: 10, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink3)
            }
            .padding(.horizontal, 10)
            .frame(maxWidth: .infinity, minHeight: 50, alignment: .leading)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .background(NomiTheme.surface.opacity(0.94), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.8))
    }

    private var routinesRow: some View {
        NavigationLink(value: NomiDetailDestination.routines) {
            HStack(spacing: 9) {
                Image(systemName: "repeat")
                    .font(.system(size: 12, weight: .medium))
                    .foregroundStyle(NomiTheme.accent)
                    .frame(width: 24, height: 24)
                    .background(NomiTheme.accentSoft, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
                VStack(alignment: .leading, spacing: 2) {
                    Text("Routines")
                        .font(.nomi(.subheadline, weight: .medium))
                        .foregroundStyle(NomiTheme.ink)
                    Text("Automatisations visibles et contrôlées")
                        .font(.nomi(.caption2))
                        .foregroundStyle(NomiTheme.ink3)
                        .lineLimit(1)
                }
                Spacer()
                Image(systemName: "chevron.right")
                    .font(.system(size: 10, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink3)
            }
            .padding(.horizontal, 10)
            .frame(maxWidth: .infinity, minHeight: 50, alignment: .leading)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .background(NomiTheme.surface.opacity(0.94), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.8))
    }

    private var privacyPanel: some View {
        panel(title: "IA ET CONFIDENTIALITÉ") {
            // Aucune IA distante n'existe dans l'application : pas de interrupteur
            // sans effet. L'information honnête suffit — le futur backend comptes
            // réintroduira un réglage réel le moment venu.
            HStack(spacing: 8) {
                Image(systemName: "checkmark.shield")
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundStyle(NomiTheme.success)
                Text("Tout est local — aucune IA distante n’est utilisée, aucune clé API n’est embarquée.")
                    .font(.nomi(.caption))
                    .foregroundStyle(NomiTheme.ink2)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Divider().overlay(NomiTheme.line.opacity(0.6))
            HStack {
                Text("Langue de transcription")
                    .font(.nomi(.subheadline, weight: .medium))
                    .foregroundStyle(NomiTheme.ink)
                Spacer()
                Picker("Langue de transcription", selection: $state.transcriptionLanguage) {
                    Text("Français").tag("fr-FR")
                    Text("English").tag("en-US")
                }
                .pickerStyle(.menu)
                .labelsHidden()
                .tint(NomiTheme.ink2)
            }
            .frame(minHeight: 36)
        }
    }

    /// « Ce que Nomi a retenu de vous » — chaque adaptation est lisible,
    ///modifiable et réversible ici. La doctrine du produit rendue visible.
    private var adaptationPanel: some View {
        panel(title: "NOMI S'ADAPTE À VOUS") {
            HStack {
                Text("Lecture des nombres")
                    .font(.nomi(.subheadline, weight: .medium))
                    .foregroundStyle(NomiTheme.ink)
                Spacer()
                Picker("Lecture des nombres", selection: $state.numberMode) {
                    ForEach(NumberMode.allCases, id: \.self) { mode in
                        Text(mode.frenchTitle).tag(mode)
                    }
                }
                .pickerStyle(.menu)
                .labelsHidden()
                .tint(NomiTheme.ink2)
            }
            .frame(minHeight: 36)
            Text("Exemple — 45 minutes deviennent « \(state.renderDuration(minutes: 45)) » et 14 h 30 « \(state.renderClock(exampleTime)) ».")
                .font(.nomi(.caption))
                .foregroundStyle(NomiTheme.ink2)
                .fixedSize(horizontal: false, vertical: true)
            Divider().overlay(NomiTheme.line.opacity(0.6))
            HStack {
                Text("Votre journée")
                    .font(.nomi(.subheadline, weight: .medium))
                    .foregroundStyle(NomiTheme.ink)
                Spacer()
                Text("\(state.dayStructure.startMinutes / 60) h – \(state.dayStructure.endMinutes / 60) h")
                    .font(.nomi(.subheadline))
                    .foregroundStyle(NomiTheme.ink2)
            }
            .frame(minHeight: 30)
            HStack(alignment: .top, spacing: 8) {
                Image(systemName: "bell")
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(NomiTheme.ink3)
                    .padding(.top, 2)
                Text("Les tâches avec échéance produisent un rappel local au début de votre journée — rien d'autre n'est notifié, rien ne quitte l'appareil.")
                    .font(.nomi(.caption))
                    .foregroundStyle(NomiTheme.ink2)
                    .fixedSize(horizontal: false, vertical: true)
            }
            .padding(.top, 4)
            Button {
                editingAdaptation = true
            } label: {
                Label("Modifier les repères et la lecture", systemImage: "slider.horizontal.3")
                    .font(.nomi(.subheadline, weight: .medium))
                    .foregroundStyle(NomiTheme.accent)
            }
            .buttonStyle(.plain)
            .padding(.top, 2)
            Text("Ces repères donnent sens à « avant le déjeuner » ou « en fin de journée » — tout reste réversible.")
                .font(.nomi(.caption))
                .foregroundStyle(NomiTheme.ink3)
                .fixedSize(horizontal: false, vertical: true)
            if let pace = state.personalPaceRatio {
                Divider().overlay(NomiTheme.line.opacity(0.6))
                HStack(alignment: .top, spacing: 8) {
                    Image(systemName: "clock.arrow.2.circlepath")
                        .font(.system(size: 12, weight: .semibold))
                        .foregroundStyle(NomiTheme.ink3)
                        .padding(.top, 2)
                    VStack(alignment: .leading, spacing: 3) {
                        Text("Ce que Nomi a mesuré")
                            .font(.nomi(.subheadline, weight: .medium))
                            .foregroundStyle(NomiTheme.ink)
                        Text("Sur vos focus réels, vos tâches prennent plutôt \(ReadableNumbers.pace(pace)). Ce rythme est mesuré, pas deviné — et il n'est utilisé que pour vous informer.")
                            .font(.nomi(.caption))
                            .foregroundStyle(NomiTheme.ink2)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                }
            }
        }
    }

    @State private var editingAdaptation = false

    private var exampleTime: Date {
        var components = Calendar.current.dateComponents([.year, .month, .day], from: .now)
        components.hour = 14
        components.minute = 30
        return Calendar.current.date(from: components) ?? .now
    }

    private var accessibilityPanel: some View {
        panel(title: "LECTURE ET ACCESSIBILITÉ") {
            settingLine("Dynamic Type", detail: "Les titres et listes suivent la taille système.")
            Divider().overlay(NomiTheme.line.opacity(0.6))
            settingLine("Contraste et mouvement", detail: "Les réglages iOS correspondants restent la source de vérité.")
            Divider().overlay(NomiTheme.line.opacity(0.6))
            settingLine("VoiceOver", detail: "Actions nommées, états désactivés et contenu sous palette masqué.")
        }
    }

    private var functionalStatePanel: some View {
        panel(title: "CE QUE NOMI FAIT AUJOURD'HUI") {
            stateLine(true, "Tâches, focus et calculs fonctionnent entièrement sur cet appareil")
            stateLine(true, "La transcription utilise la reconnaissance vocale d'Apple, sans envoyer l'audio")
            stateLine(true, "Gemma 4 répond localement une fois téléchargé")
            stateLine(false, "Notifications, iCloud et partage de documents pas encore disponibles")
        }
    }

    private func panel<Content: View>(title: String, @ViewBuilder content: () -> Content) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(title)
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(NomiTheme.ink3)
                .padding(.horizontal, 1)
            VStack(alignment: .leading, spacing: 9) { content() }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(12)
                .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
        }
    }

    private func settingLine(_ title: String, detail: String) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(title)
                .font(.nomi(.subheadline, weight: .medium))
                .foregroundStyle(NomiTheme.ink)
            Text(detail)
                .font(.nomi(.caption))
                .foregroundStyle(NomiTheme.ink2)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private func stateLine(_ available: Bool, _ text: String) -> some View {
        Label(text, systemImage: available ? "checkmark.circle" : "circle.dashed")
            .font(.nomi(.caption))
            .foregroundStyle(available ? NomiTheme.ink2 : NomiTheme.ink3)
            .fixedSize(horizontal: false, vertical: true)
    }
}
