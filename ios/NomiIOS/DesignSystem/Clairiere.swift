import SwiftUI

/// Jetons « Clairière » pour iPhone — interprétation mobile du langage desktop :
/// lumière dorée filtrant du haut, orbe de présence, braise d'action,
/// mousse pour le vérifié, ambre pour l'incertain, mono tabulaire.
/// Valeurs converties des oklch du document de design vers leurs approximations hex.
public enum ClairiereTheme {
    public static let canvas = NomiTheme.canvas
    public static let surface = NomiTheme.surface
    public static let surface2 = NomiTheme.surface2
    public static let line = NomiTheme.line
    public static let line2 = NomiTheme.line

    public static let ink = NomiTheme.ink
    public static let ink2 = NomiTheme.ink2
    public static let ink3 = NomiTheme.ink3

    public static let braise = NomiTheme.accent
    public static let braiseSoft = NomiTheme.accentSoft

    public static let lumiere = NomiTheme.lumiere
    public static let lumiereSoft = NomiTheme.lumiere

    public static let mousse = NomiTheme.mousse
    public static let mousseSoft = NomiTheme.successSoft

    public static let ambre = NomiTheme.warning
    public static let ambreSoft = NomiTheme.warningSoft

    public static let meetInk = NomiTheme.meetInk

    public static let cardRadius: CGFloat = 24
    public static let innerRadius: CGFloat = 16
}

/// Lumière dorée qui filtre du haut de l'écran, comme au travers des feuilles.
/// Discrète : une présence, jamais une nappe.
public struct ClairiereLight: View {
    public init() {}

    public var body: some View {
        GeometryReader { geo in
            ZStack(alignment: .top) {
                RadialGradient(
                    colors: [ClairiereTheme.lumiereSoft.opacity(0.20), .clear],
                    center: UnitPoint(x: 0.72, y: -0.12),
                    startRadius: 0,
                    endRadius: geo.size.width * 1.1
                )
                RadialGradient(
                    colors: [ClairiereTheme.lumiereSoft.opacity(0.09), .clear],
                    center: UnitPoint(x: 0.15, y: -0.08),
                    startRadius: 0,
                    endRadius: geo.size.width * 0.7
                )
            }
        }
        .allowsHitTesting(false)
    }
}

public extension View {
    func clairiereScreenBackground() -> some View {
        background {
            ZStack {
                ClairiereTheme.canvas
                ClairiereLight()
            }
            .ignoresSafeArea()
        }
    }
}

/// L'orbe — présence de Nomi. Sphère dorée lumineuse, jamais un avatar cartoon.
public struct NomiOrb: View {
    public var size: CGFloat

    public init(size: CGFloat = 34) {
        self.size = size
    }

    public var body: some View {
        Circle()
            .fill(
                RadialGradient(
                    colors: [
                        Color(red: 0.99, green: 0.90, blue: 0.66),
                        Color(red: 0.94, green: 0.78, blue: 0.39),
                        Color(red: 0.72, green: 0.51, blue: 0.16)
                    ],
                    center: UnitPoint(x: 0.32, y: 0.28),
                    startRadius: 0,
                    endRadius: size * 1.15
                )
            )
            .overlay {
                Circle()
                    .strokeBorder(Color(red: 0.65, green: 0.48, blue: 0.18).opacity(0.35), lineWidth: 1)
            }
            .overlay(alignment: .top) {
                Ellipse()
                    .fill(Color.white.opacity(0.65))
                    .frame(width: size * 0.42, height: size * 0.2)
                    .blur(radius: size * 0.09)
                    .offset(y: size * 0.1)
            }
            .shadow(color: Color(red: 0.6, green: 0.45, blue: 0.15).opacity(0.5), radius: size * 0.16, y: size * 0.06)
            .frame(width: size, height: size)
            .accessibilityHidden(true)
    }
}

/// Carte Clairière — surface chaude, coin continu 24, ombre douce et chaude.
public struct ClairiereCardModifier: ViewModifier {
    public func body(content: Content) -> some View {
        content
            .background(ClairiereTheme.surface, in: RoundedRectangle(cornerRadius: ClairiereTheme.cardRadius, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: ClairiereTheme.cardRadius, style: .continuous).strokeBorder(ClairiereTheme.line, lineWidth: 1))
            .shadow(color: Color(red: 0.3, green: 0.25, blue: 0.15).opacity(0.07), radius: 12, y: 5)
            .shadow(color: Color(red: 0.3, green: 0.25, blue: 0.15).opacity(0.05), radius: 2, y: 1)
    }
}

public extension View {
    func clairiereCard() -> some View {
        modifier(ClairiereCardModifier())
    }
}

/// Lisière lumineuse en haut de la carte héro — la signature « lumière au travers ».
public struct LumiereEdge: View {
    public init() {}

    public var body: some View {
        VStack(spacing: 0) {
            Rectangle()
                .fill(
                    LinearGradient(
                        colors: [.clear, ClairiereTheme.lumiere, .clear],
                        startPoint: .leading,
                        endPoint: .trailing
                    )
                )
                .frame(height: 2)
                .padding(.horizontal, 30)
            RadialGradient(
                colors: [ClairiereTheme.lumiereSoft.opacity(0.28), .clear],
                center: UnitPoint(x: 0.68, y: 0),
                startRadius: 0,
                endRadius: 130
            )
            .frame(height: 54)
            .allowsHitTesting(false)
            Spacer()
        }
        .allowsHitTesting(false)
    }
}

/// Bouton principal — braise, 50 pt de haut, pensé pour le pouce.
public struct ClairierePrimaryButtonStyle: ButtonStyle {
    public init() {}
    public func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.nomi(.body, weight: .semibold))
            .foregroundStyle(Color.dynamic(light: "FDFAF5", dark: "2A1D16"))
            .frame(maxWidth: .infinity)
            .frame(minHeight: 50)
            .background(ClairiereTheme.braise, in: RoundedRectangle(cornerRadius: ClairiereTheme.innerRadius, style: .continuous))
            .overlay(alignment: .top) {
                RoundedRectangle(cornerRadius: ClairiereTheme.innerRadius, style: .continuous)
                    .strokeBorder(Color.white.opacity(0.001), lineWidth: 0)
            }
            .shadow(color: ClairiereTheme.braise.opacity(0.3), radius: 4, y: 2)
            .opacity(configuration.isPressed ? 0.8 : 1)
            .scaleEffect(configuration.isPressed ? 0.985 : 1, anchor: .center)
    }
}

public struct ClairiereSecondaryButtonStyle: ButtonStyle {
    public init() {}
    public func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.nomi(.subheadline, weight: .semibold))
            .foregroundStyle(ClairiereTheme.ink)
            .frame(maxWidth: .infinity)
            .frame(minHeight: 44)
            .background(ClairiereTheme.surface2, in: RoundedRectangle(cornerRadius: ClairiereTheme.innerRadius, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: ClairiereTheme.innerRadius, style: .continuous).strokeBorder(ClairiereTheme.line, lineWidth: 1))
            .opacity(configuration.isPressed ? 0.7 : 1)
    }
}

public struct ClairiereGhostButtonStyle: ButtonStyle {
    public init() {}
    public func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.nomi(.subheadline, weight: .semibold))
            .foregroundStyle(ClairiereTheme.ink2)
            .frame(maxWidth: .infinity)
            .frame(minHeight: 44)
            .opacity(configuration.isPressed ? 0.6 : 1)
    }
}

extension ButtonStyle where Self == ClairierePrimaryButtonStyle {
    public static var clairierePrimary: ClairierePrimaryButtonStyle { ClairierePrimaryButtonStyle() }
}
extension ButtonStyle where Self == ClairiereSecondaryButtonStyle {
    public static var clairiereSecondary: ClairiereSecondaryButtonStyle { ClairiereSecondaryButtonStyle() }
}
extension ButtonStyle where Self == ClairiereGhostButtonStyle {
    public static var clairiereGhost: ClairiereGhostButtonStyle { ClairiereGhostButtonStyle() }
}

/// Titre de section discret, capitales espacées.
public struct ClairiereSectionLabel: View {
    public var title: String
    public var trailing: String?

    public init(_ title: String, trailing: String? = nil) {
        self.title = title
        self.trailing = trailing
    }

    public var body: some View {
        HStack(alignment: .firstTextBaseline) {
            Text(title.uppercased())
                .font(.nomi(.footnote, weight: .bold))
                .tracking(1.4)
                .foregroundStyle(ClairiereTheme.ink3)
            Spacer()
            if let trailing {
                Text(trailing)
                    .font(.nomi(.footnote))
                    .foregroundStyle(ClairiereTheme.ink3)
            }
        }
        .padding(.horizontal, 4)
    }
}
