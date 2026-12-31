import SwiftUI
import NomiCore

/// Briefing de la journée — à la demande, jamais silencieux. Les faits sont
/// calculés par le moteur déterministe ; si Gemma est installé, il peut les
/// rédiger en phrases. L'IA habille les faits, elle ne les invente pas :
/// tout chiffre non traçable dans sa rédaction est masqué par la doctrine
/// habituelle du produit.
struct BriefingSheet: View {
    @EnvironmentObject private var state: AppState
    @Environment(\.dismiss) private var dismiss
    @State private var narrative: String?
    @State private var generating = false
    @State private var generationFailed = false

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    factsSection
                    narrativeSection
                }
                .padding(20)
            }
            .nomiScreenBackground()
            .navigationTitle("Briefing de la journée")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) {
                    Button("Fermer") { dismiss() }
                }
            }
        }
    }

    private var factsSection: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("LES FAITS — CALCULÉS")
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(NomiTheme.ink3)
            VStack(alignment: .leading, spacing: 6) {
                ForEach(state.briefingFacts, id: \.self) { fact in
                    HStack(alignment: .top, spacing: 8) {
                        Circle()
                            .fill(NomiTheme.accent)
                            .frame(width: 5, height: 5)
                            .padding(.top, 6)
                        Text(fact)
                            .font(.nomi(.subheadline))
                            .foregroundStyle(NomiTheme.ink)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                }
            }
            .padding(14)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
        }
    }

    private var narrativeSection: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("EN PHRASES — GEMMA, LOCAL")
                .font(.nomi(.caption2, weight: .bold))
                .tracking(1.1)
                .foregroundStyle(NomiTheme.ink3)
            if let narrative {
                Text(narrative)
                    .font(.nomi(.subheadline))
                    .foregroundStyle(NomiTheme.ink)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(14)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(NomiTheme.surface.opacity(0.93), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(NomiTheme.line.opacity(0.82), lineWidth: 0.7))
            } else if generating {
                HStack(spacing: 8) {
                    ProgressView()
                        .controlSize(.small)
                    Text("Gemma rédige sur votre iPhone…")
                        .font(.nomi(.footnote))
                        .foregroundStyle(NomiTheme.ink2)
                }
                .padding(.vertical, 8)
            } else {
                Button {
                    generateNarrative()
                } label: {
                    Label("Rédiger en phrases avec Gemma", systemImage: "text.bubble")
                        .font(.nomi(.subheadline, weight: .medium))
                        .foregroundStyle(NomiTheme.accent)
                }
                .buttonStyle(.plain)
                if generationFailed {
                    Text("Gemma n'est pas installé — les faits ci-dessus restent complets sans lui.")
                        .font(.nomi(.caption))
                        .foregroundStyle(NomiTheme.ink3)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
        }
    }

    private func generateNarrative() {
        guard let modelURL = state.gemmaManager.selectedModelURL else {
            generationFailed = true
            return
        }
        generating = true
        generationFailed = false
        let facts = state.briefingFacts.joined(separator: " ")
        Task {
            do {
                let text = try await state.gemmaRuntime.generateResponse(
                    userText: "Rédige ce briefing en deux ou trois phrases chaleureuses et concrètes, sans rien ajouter : \(facts)",
                    history: [],
                    productivityContext: facts,
                    modelURL: modelURL,
                    onPartial: { _ in }
                )
                await MainActor.run {
                    narrative = text
                    generating = false
                }
            } catch {
                await MainActor.run {
                    generationFailed = true
                    generating = false
                }
            }
        }
    }
}
