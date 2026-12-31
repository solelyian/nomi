import SwiftUI
import NomiCore

/// Deuxième temps du premier lancement — trois choix qui appartiennent à l'utilisateur :
/// comment il lit les nombres, à quoi ressemble sa journée, et c'est tout.
/// Pas de test, pas de profil cognitif, pas de diagnostic demandé — la
/// doctrine du produit, et chaque choix reste modifiable dans les réglages.
struct AdaptationSetupView: View {
    @EnvironmentObject private var state: AppState
    let finish: () -> Void
    @State private var page = 0
    @State private var startMinutes = 9 * 60
    @State private var lunchStartMinutes = 12 * 60 + 30
    @State private var lunchEndMinutes = 13 * 60 + 30
    @State private var endMinutes = 18 * 60

    var body: some View {
        VStack(spacing: 0) {
            TabView(selection: $page) {
                numbersPage.tag(0)
                dayPage.tag(1)
                readyPage.tag(2)
            }
            .tabViewStyle(.page(indexDisplayMode: .never))
            HStack(spacing: 6) {
                ForEach(0..<3, id: \.self) { index in
                    Capsule()
                        .fill(index == page ? ClairiereTheme.ink : ClairiereTheme.line)
                        .frame(width: index == page ? 22 : 7, height: 7)
                }
            }
            .padding(.bottom, 18)
            if page < 2 {
                Button("Continuer") { withAnimation { page += 1 } }
                    .buttonStyle(.clairierePrimary)
                    .padding(.horizontal, 26)
            } else {
                Button("Commencer") {
                    state.onboarded = true
                    finish()
                }
                .buttonStyle(.clairierePrimary)
                .padding(.horizontal, 26)
            }
            Spacer().frame(height: 30)
        }
        .clairiereScreenBackground()
        .interactiveDismissDisabled()
    }

    // MARK: — 1 · Comment préférez-vous voir les chiffres ?

    private var numbersPage: some View {
        VStack(alignment: .leading, spacing: 18) {
            Text("Comment préférez-vous voir les chiffres ?")
                .font(.nomi(.title2, weight: .bold))
                .foregroundStyle(ClairiereTheme.ink)
                .fixedSize(horizontal: false, vertical: true)
            Text("Une durée, une heure, un montant : Nomi les dit comme vous les lisez sans effort. Les chiffres exacts restent toujours disponibles — jamais imposés.")
                .font(.nomi(.subheadline))
                .foregroundStyle(ClairiereTheme.ink2)
                .fixedSize(horizontal: false, vertical: true)
            ForEach(NumberMode.allCases, id: \.self) { mode in
                Button {
                    state.numberMode = mode
                } label: {
                    HStack(spacing: 13) {
                        Image(systemName: state.numberMode == mode ? "checkmark.circle.fill" : "circle")
                            .font(.system(size: 19, weight: .semibold))
                            .foregroundStyle(state.numberMode == mode ? ClairiereTheme.mousse : ClairiereTheme.ink3)
                        VStack(alignment: .leading, spacing: 3) {
                            Text(mode.frenchTitle)
                                .font(.nomi(.subheadline, weight: .bold))
                                .foregroundStyle(ClairiereTheme.ink)
                            Text(example(for: mode))
                                .font(.nomi(.footnote))
                                .foregroundStyle(ClairiereTheme.ink2)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                        Spacer(minLength: 0)
                    }
                    .padding(14)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(ClairiereTheme.surface.opacity(state.numberMode == mode ? 1 : 0.6), in: RoundedRectangle(cornerRadius: 15, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 15, style: .continuous).stroke(state.numberMode == mode ? ClairiereTheme.mousse.opacity(0.7) : ClairiereTheme.line, lineWidth: state.numberMode == mode ? 1.4 : 0.8))
                }
                .buttonStyle(.plain)
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 26)
        .padding(.top, 44)
    }

    private func example(for mode: NumberMode) -> String {
        let base = "« Préparer la réunion, 45 minutes, à 14 h 30 » devient :"
        let rendered: String
        switch mode {
        case .words: rendered = "« un moment moyen, au milieu de l'après-midi »"
        case .proportions: rendered = "« trois quarts d'heure, à la moitié de l'après-midi »"
        case .figures: rendered = "« 45 min, à 14h30 »"
        }
        return "\(base) \(rendered)"
    }

    // MARK: — 2 · À quoi ressemble votre journée ?

    private var dayPage: some View {
        VStack(alignment: .leading, spacing: 18) {
            Text("À quoi ressemble votre journée ?")
                .font(.nomi(.title2, weight: .bold))
                .foregroundStyle(ClairiereTheme.ink)
            Text("« Avant le déjeuner » ou « en fin de journée » ne veulent rien dire sans vos repères. Quatre horaires suffisent — modifiables à tout moment.")
                .font(.nomi(.subheadline))
                .foregroundStyle(ClairiereTheme.ink2)
                .fixedSize(horizontal: false, vertical: true)
            dayPicker("La journée commence vers", minutes: $startMinutes)
            dayPicker("Le déjeuner vers", minutes: $lunchStartMinutes)
            dayPicker("La reprise vers", minutes: $lunchEndMinutes)
            dayPicker("La journée se termine vers", minutes: $endMinutes)
            if !previewValid {
                Text("Ces horaires ne se suivent pas — vérifiez l'ordre.")
                    .font(.nomi(.footnote, weight: .semibold))
                    .foregroundStyle(ClairiereTheme.braise)
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 26)
        .padding(.top, 44)
    }

    private var previewValid: Bool {
        startMinutes < lunchStartMinutes && lunchStartMinutes < lunchEndMinutes && lunchEndMinutes < endMinutes
    }

    private func dayPicker(_ label: String, minutes: Binding<Int>) -> some View {
        HStack {
            Text(label)
                .font(.nomi(.subheadline, weight: .medium))
                .foregroundStyle(ClairiereTheme.ink)
            Spacer()
            Picker(label, selection: minutes) {
                ForEach(Array(stride(from: 5 * 60, through: 23 * 60, by: 30)), id: \.self) { value in
                    Text(String(format: "%d h %02d", value / 60, value % 60)).tag(value)
                }
            }
            .pickerStyle(.menu)
            .labelsHidden()
            .tint(ClairiereTheme.ink2)
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 9)
        .background(ClairiereTheme.surface.opacity(0.8), in: RoundedRectangle(cornerRadius: 13, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 13, style: .continuous).stroke(ClairiereTheme.line, lineWidth: 0.8))
        .onChange(of: minutes.wrappedValue) { _, _ in saveDay() }
    }

    private func saveDay() {
        let structure = DayStructure(startMinutes: startMinutes, lunchStartMinutes: lunchStartMinutes, lunchEndMinutes: lunchEndMinutes, endMinutes: endMinutes)
        if structure.isValid { state.dayStructure = structure }
    }

    // MARK: — 3 · Prêt

    private var readyPage: some View {
        VStack(alignment: .leading, spacing: 18) {
            Spacer().frame(height: 30)
            Text("C'est tout.")
                .font(.nomi(.largeTitle, weight: .bold))
                .foregroundStyle(ClairiereTheme.ink)
            Text("Pas de test de calcul, pas de profil cognitif à remplir. Nomi observe ce que vous acceptez et ce que vous changez — et vous verrez toujours ce qu'elle a retenu, dans les réglages.")
                .font(.nomi(.body))
                .foregroundStyle(ClairiereTheme.ink2)
                .fixedSize(horizontal: false, vertical: true)
            VStack(alignment: .leading, spacing: 10) {
                honestyRow("Tout est calculé et stocké sur cet appareil")
                honestyRow("Aucun compte requis pour l'instant")
                honestyRow("Chaque choix de cet écran est réversible dans Réglages")
            }
            .padding(16)
            .frame(maxWidth: .infinity, alignment: .leading)
            .clairiereCard()
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 26)
        .padding(.top, 44)
    }

    private func honestyRow(_ text: String) -> some View {
        HStack(spacing: 9) {
            Image(systemName: "checkmark")
                .font(.system(size: 11, weight: .bold))
                .foregroundStyle(ClairiereTheme.mousse)
            Text(text)
                .font(.nomi(.footnote))
                .foregroundStyle(ClairiereTheme.ink2)
                .fixedSize(horizontal: false, vertical: true)
        }
    }
}
