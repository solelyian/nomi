import Foundation

/// Une étape de calcul proposée par le modèle — jamais calculée par lui.
public struct CalcPlanStep: Equatable, Sendable {
    public let id: String
    public let expression: String
    public let unit: String
}

/// Résultat d'une étape, calculé par le noyau et recoupé par le vérificateur.
public struct CalcStepResult: Equatable, Sendable {
    public let id: String
    public let expression: String
    public let value: Rational?
    public let unit: String
    public let verified: Bool
    /// Code monnaie si la valeur est dimensionnée (EUR/USD/GBP) — vide sinon.
    public let dimension: String

    public init(id: String, expression: String, value: Rational?, unit: String, verified: Bool, dimension: String = "") {
        self.id = id
        self.expression = expression
        self.value = value
        self.unit = unit
        self.verified = verified
        self.dimension = dimension
    }
}

/// Certificat de calcul — structure vérifiable, jamais du texte libre (SPEC 7.3).
public struct CalcCertificate: Equatable, Sendable, Codable {
    public let engine: String
    public let steps: [CertificateStep]
    public let grounding: String
    public let verifier: String
    public let status: String

    public struct CertificateStep: Equatable, Sendable, Codable {
        public let id: String
        public let expression: String
        public let value: String
        public let unit: String
        public let dimension: String
    }

    /// Forme JSON consignée — stable, triée, sans texte libre.
    public func jsonString() -> String? {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.sortedKeys]
        guard let data = try? encoder.encode(self) else { return nil }
        return String(data: data, encoding: .utf8)
    }
}

/// Pipeline de calcul déterministe — calc-spec/SPEC.md et deterministic_calculation_system.md.
/// Le modèle propose un plan JSON ; toute la chaîne numérique est ensuite mécanique :
/// ancrage des opérandes dans la demande, calcul exact recoupé, composition des
/// chiffres par substitution de marqueurs, masquage de tout chiffre intraçable.
public enum CalcPipeline {
    public static let maxSteps = 12

    /// Constantes utilisables sans provenance : comptages usuels et unités de temps — SPEC.
    static let constants: [Rational] = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 24, 30, 31, 52, 60, 100, 365, 1000]
        .map { Rational(integer: BigInt(magnitude: BigUInt(UInt64($0)), negative: false)) }

    // MARK: Lecture du plan JSON

    /// Extraction tolérante du plan : premier `{` au dernier `}`, jamais d'erreur —
    /// un plan illisible signifie simplement « pas de calcul ».
    /// Plan de classification : le modèle nomme un schéma du catalogue et remplit
    /// les slots — il ne pose plus de formule du tout (strate 1, §8.2).
    public struct SchemaPlan: Equatable, Sendable {
        public let schema: String
        public let slots: [String: Rational]
        public let answer: String
    }

    /// Lit un plan de classification JSON. Slots en littéraux canoniques stricts ;
    /// tout slot illisible invalide le plan — jamais de lecture approximative.
    public static func parseSchemaPlan(_ text: String) -> SchemaPlan? {
        guard let start = text.firstIndex(of: "{"), let end = text.lastIndex(of: "}"), end > start else { return nil }
        let slice = String(text[start...end])
        guard let data = slice.data(using: .utf8),
              let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let schema = json["schema"] as? String,
              let rawSlots = json["slots"] as? [String: Any] else { return nil }
        var slots: [String: Rational] = [:]
        for (key, value) in rawSlots {
            guard key.count <= 32, key.allSatisfy({ ($0 >= "a" && $0 <= "z") || ($0 >= "0" && $0 <= "9") || $0 == "_" }) else { return nil }
            let literal: String
            if let text = value as? String { literal = text }
            else if let number = value as? NSNumber { literal = number.stringValue }
            else { return nil }
            guard let parsed = Rational(decimalLiteral: literal.replacingOccurrences(of: ",", with: ".")) else { return nil }
            slots[key] = parsed
        }
        let answer = (json["answer"] as? String) ?? ""
        return SchemaPlan(schema: schema, slots: slots, answer: answer)
    }

    /// Ancrage des slots : chaque valeur doit être traçable vers la demande, une
    /// constante autorisée ou une variante de taux — même règle que les expressions.
    public static func slotsGrounded(_ slots: [String: Rational], known: [Rational]) -> Bool {
        let hundred = Rational(integer: BigInt(magnitude: BigUInt(100), negative: false))
        let one = Rational(integer: BigInt(magnitude: BigUInt(1), negative: false))
        var values = Set(known.map { $0.magnitude })
        for constant in constants { values.insert(constant.magnitude) }
        for base in Array(values) {
            values.insert(base / hundred)
            values.insert(one + base / hundred)
            values.insert(one - base / hundred)
        }
        return slots.values.allSatisfy { values.contains($0.magnitude) || $0.isZero && values.contains(zeroMagnitude) }
    }

    private static var zeroMagnitude: Rational { Rational(integer: BigInt(magnitude: BigUInt(0), negative: false)) }

    /// Applique un plan de classification : ancrage des slots exigé, puis calcul
    /// mécanique du schéma avec invariants et vérification inverse — tout écart
    /// est bloquant, jamais de repli.

    // MARK: — Strate 4 : friction adaptative

    /// Incertitude mesurable détectée avant tout chiffre — la seule réponse
    /// honnête est une question composée mécaniquement, jamais un calcul silencieux.
    public enum SchemaFriction: Equatable, Sendable {
        /// Slots requis absents du plan — on demande les valeurs manquantes.
        case missingSlots(schema: String, missing: [String])
        /// Slots présents mais intraçables dans la demande — le modèle a inventé
        /// un nombre ; l'utilisateur, seul oracle, doit confirmer ou corriger.
        case ungroundedSlots(schema: String, names: [String])
        /// Invariant de domaine violé — la classification est probablement fausse.
        case invariantViolation(schema: String, detail: String)

        /// Question en français composée mécaniquement — pas de texte généré.
        public var question: String {
            switch self {
            case let .missingSlots(schema, missing):
                let labels = missing.map { CalcSchemas.slotLabels[$0] ?? $0 }.joined(separator: " et ")
                return "J'ai reconnu un calcul de type « \(schema) », mais il me manque \(labels). Pouvez-vous préciser ?"
            case let .ungroundedSlots(schema, names):
                let labels = names.map { CalcSchemas.slotLabels[$0] ?? $0 }.joined(separator: " et ")
                return "Avant de calculer (« \(schema) ») : je ne retrouve pas \(labels) dans votre demande. Pouvez-vous confirmer ou corriger ces valeurs ? Je ne calcule pas sur des nombres incertains."
            case let .invariantViolation(schema, detail):
                return "Ce calcul ressemble à « \(schema) », mais les valeurs en violent les propriétés (\(detail)) — la classification est probablement fausse. Pouvez-vous reformuler votre demande ?"
            }
        }
    }

    /// Analyse déterministe de l'incertitude quand un schéma du catalogue a été
    /// classé mais ne peut pas produire un résultat vérifié. Renvoie nil quand
    /// l'échec n'est pas explicable — repli ordinaire.
    public static func analyzeSchemaFriction(_ plan: SchemaPlan, known: [Rational]) -> SchemaFriction? {
        let required = CalcSchemas.requiredSlots[plan.schema] ?? []
        let missing = required.filter { plan.slots[$0] == nil }
        // Au moins un slot ancré : la classification a une prise réelle sur la
        // demande — sinon l'échec n'est pas de la friction mais du bruit.
        let anchoredCount = plan.slots.filter { slot in
            slotGrounded(slot.value, known: known)
        }.count
        if !missing.isEmpty, anchoredCount > 0 {
            return .missingSlots(schema: plan.schema, missing: missing)
        }
        let ungrounded = plan.slots.filter { slot in
            !slotGrounded(slot.value, known: known)
        }.map(\.key).sorted()
        if !ungrounded.isEmpty, anchoredCount > 0 {
            return .ungroundedSlots(schema: plan.schema, names: ungrounded)
        }
        if missing.isEmpty, ungrounded.isEmpty {
            do {
                _ = try CalcSchemas.apply(plan.schema, slots: plan.slots)
            } catch let SchemaError.invariantViolated(detail) {
                return .invariantViolation(schema: plan.schema, detail: detail)
            } catch {
                return nil
            }
        }
        return nil
    }

    /// Un slot est ancré s'il est traçable dans la demande, une constante
    /// structurelle ou une variante de taux admise — même logique que le
    /// verrouillage collectif, mais slot par slot.
    private static func slotGrounded(_ value: Rational, known: [Rational]) -> Bool {
        let hundred = Rational(integer: BigInt(magnitude: BigUInt(100), negative: false))
        let one = Rational(integer: BigInt(magnitude: BigUInt(1), negative: false))
        var values = Set(known.map { $0.magnitude })
        for constant in constants { values.insert(constant.magnitude) }
        for base in Array(values) {
            values.insert(base / hundred)
            values.insert(one + base / hundred)
            values.insert(one - base / hundred)
        }
        return values.contains(value.magnitude) || value.isZero
    }

    public static func runSchema(_ plan: SchemaPlan, known: [Rational]) -> SchemaOutcome? {
        guard slotsGrounded(plan.slots, known: known) else { return nil }
        guard let outcome = try? CalcSchemas.apply(plan.schema, slots: plan.slots) else { return nil }
        guard outcome.invariantsHeld, outcome.inverseVerified else { return nil }
        return outcome
    }

    public static func parsePlan(_ text: String) -> (calculates: Bool, steps: [CalcPlanStep], answer: String) {
        guard let start = text.firstIndex(of: "{"), let end = text.lastIndex(of: "}"), end > start,
              let data = String(text[start...end]).data(using: .utf8),
              let object = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            return (false, [], "")
        }
        var steps: [CalcPlanStep] = []
        if let rawSteps = object["steps"] as? [[String: Any]] {
            for raw in rawSteps.prefix(maxSteps) {
                let id = (raw["id"] as? String) ?? ""
                let expression = ((raw["expr"] as? String) ?? "")
                    .replacingOccurrences(of: "{", with: "").replacingOccurrences(of: "}", with: "")
                let unit = String(((raw["unit"] as? String) ?? "").prefix(12))
                guard isValidIdentifier(id), !expression.isEmpty, expression.count <= CalcKernel.maxLength else { continue }
                steps.append(CalcPlanStep(id: id, expression: expression, unit: unit))
            }
        }
        let answer = ((object["answer"] as? String) ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        let calculates = steps.isEmpty == false
        return (calculates, steps, answer)
    }

    static func isValidIdentifier(_ id: String) -> Bool {
        guard id.count <= 32, let first = id.first,
              (first >= "a" && first <= "z") || (first >= "A" && first <= "Z") else { return false }
        return id.allSatisfy {
            ($0 >= "a" && $0 <= "z") || ($0 >= "A" && $0 <= "Z") || ($0 >= "0" && $0 <= "9") || $0 == "_"
        }
    }

    // MARK: Extraction de nombres dans un texte libre

    private static let numberPattern = try! NSRegularExpression(
        pattern: #"(?<![\w.,])\d{1,3}(?:[\x{202F}\x{00A0} ]\d{3})+(?:[.,]\d+)?|(?<![\w.,])\d+(?:[.,]\d+)*"#)
    private static let datePattern = try! NSRegularExpression(
        pattern: #"\b\d{1,2}/\d{1,2}(?:/\d{2,4})?\b|\b\d{4}-\d{2}-\d{2}\b|\b\d{1,2} ?[:hH] ?\d{2}\b"#)

    /// Lectures rationnelles exactes d'un fragment numérique : forme à virgule
    /// et forme à point quand les deux sont plausibles, groupement de milliers retiré.
    static func readings(_ fragment: String) -> [Rational] {
        var clean = fragment
            .replacingOccurrences(of: "\u{202F}", with: "")
            .replacingOccurrences(of: "\u{00A0}", with: "")
        // Groupement par espace simple : validé comme dans le noyau.
        while let range = clean.range(of: #"(?<=\d) (?=\d{3}(?!\d))"#, options: .regularExpression) {
            clean.removeSubrange(range)
        }
        clean = clean.replacingOccurrences(of: " ", with: "")
        let commas = clean.filter { $0 == "," }.count
        let dots = clean.filter { $0 == "." }.count
        var forms: [String] = []
        if commas + dots == 0 { forms = [clean] }
        else if commas == 1, dots == 0 { forms = [clean.replacingOccurrences(of: ",", with: ".")] }
        else if dots == 1, commas == 0 { forms = [clean] }
        else {
            // Formes ambiguës : les deux lectures candidates.
            forms = [clean.replacingOccurrences(of: ",", with: "."), clean.replacingOccurrences(of: ".", with: "")]
        }
        var result: [Rational] = []
        for form in forms {
            guard form.filter({ $0 == "." }).count <= 1,
                  !form.hasPrefix("."), !form.hasSuffix("."),
                  form.allSatisfy({ ($0 >= "0" && $0 <= "9") || $0 == "." }),
                  let value = Rational(decimalLiteral: form) else { continue }
            if !result.contains(value) { result.append(value) }
        }
        return result
    }

    /// Nombres présents dans un texte libre (demande utilisateur, contexte).
    public static func extractNumbers(_ text: String) -> [Rational] {
        let nsrange = NSRange(text.startIndex..., in: text)
        var numbers: [Rational] = []
        for match in numberPattern.matches(in: text, range: nsrange) {
            guard let range = Range(match.range, in: text) else { continue }
            for value in readings(String(text[range])) where !numbers.contains(value) {
                numbers.append(value)
            }
        }
        return numbers
    }

    // MARK: Ancrage

    /// Une étape n'est vérifiable que si chaque nombre de son expression provient
    /// de la demande/du contexte, d'une constante admise, ou d'une variante de taux.
    public static func isGrounded(_ expression: String, known: [Rational]) -> Bool {
        var values = known.map { $0.magnitude } + constants
        values += values.flatMap { rate in
            let hundred = Rational(integer: BigInt(magnitude: BigUInt(100), negative: false))
            let one = Rational(integer: BigInt(magnitude: BigUInt(1), negative: false))
            return [rate / hundred, one + rate / hundred, one - rate / hundred]
        }
        let nsrange = NSRange(expression.startIndex..., in: expression)
        for match in numberPattern.matches(in: expression, range: nsrange) {
            guard let range = Range(match.range, in: expression) else { continue }
            let fragment = String(expression[range])
            guard fragment.first?.isNumber == true || fragment.first == "." else { continue }
            let candidates = readings(fragment)
            // Chaque fragment doit avoir AU MOINS une lecture ancrée — sinon il est inventé.
            guard candidates.contains(where: { candidate in values.contains(candidate) }) else { return false }
        }
        return true
    }

    // MARK: Calcul recoupé

    /// Évalue les étapes en chaîne — chaque identificateur ne peut se résoudre
    /// que dans une étape antérieure (SPEC 2). Le vérificateur indépendant doit
    /// produire la fraction exacte identique : tout désaccord invalide l'étape.
    public static func run(_ steps: [CalcPlanStep], known: [Rational]) -> [CalcStepResult] {
        let kernel = CalcKernel()
        let verifier = CalcVerifierEngine()
        // SPEC 3.1 : les dimensions se propagent par les identificateurs —
        // une étape référencée porte sa dimension monétaire dans les suivantes.
        var bindings: [String: Measured] = [:]
        var results: [CalcStepResult] = []
        for step in steps.prefix(maxSteps) {
            var verified = false
            var value: Rational?
            var dimension = ""
            if isGrounded(step.expression, known: known + bindings.values.map(\.value)) {
                do {
                    let kernelValue = try kernel.evaluateDimensional(step.expression, names: bindings)
                    let verifierValue = try verifier.evaluateDimensional(step.expression, names: bindings)
                    if kernelValue == verifierValue {
                        value = kernelValue.value
                        verified = true
                        bindings[step.id] = kernelValue
                        if kernelValue.dim.kind == .currency { dimension = kernelValue.dim.code }
                    }
                } catch {
                    // expression invalide, contresens dimensionnel ou borne dépassée :
                    // étape non vérifiée, jamais de repli
                }
            }
            results.append(CalcStepResult(id: step.id, expression: step.expression, value: value, unit: step.unit, verified: verified, dimension: dimension))
        }
        return results
    }

    /// Certificat d'un calcul par schéma du catalogue — la forme la plus forte :
    /// classification + slots ancrés + invariants + vérification inverse (§8).
    public static func certifySchema(_ outcome: SchemaOutcome, slots: [String: Rational], engineVersion: String = "nomi-calc/1.1") -> CalcCertificate {
        let steps = outcome.values.sorted(by: { $0.key < $1.key }).map { key, value in
            CalcCertificate.CertificateStep(
                id: key, expression: outcome.schema,
                value: value.displayFrenchForCertificate(), unit: "", dimension: "")
        }
        return CalcCertificate(engine: engineVersion, steps: steps, grounding: "anchored", verifier: "inverse", status: "verified")
    }

    /// Assemble le certificat de calcul d'une réponse — la structure affichée et
    /// consignée, que le texte généré ne peut pas imiter (SPEC 7.3).
    public static func certify(_ results: [CalcStepResult], grounded: Bool, engineVersion: String = "nomi-calc/1.1") -> CalcCertificate {
        let verifiedSteps = results.filter(\.verified).map { result in
            CalcCertificate.CertificateStep(
                id: result.id, expression: result.expression,
                value: result.value?.displayFrenchForCertificate() ?? "", unit: result.unit,
                dimension: result.dimension)
        }
        let status = !results.isEmpty && results.allSatisfy(\.verified) && grounded ? "interpreted" : "ungrounded"
        return CalcCertificate(engine: engineVersion, steps: verifiedSteps, grounding: grounded ? "anchored" : "unanchored", verifier: "agree", status: status)
    }

    // MARK: Composition mécanique

    /// Substitue les marqueurs `{id}` par les chiffres du moteur — jamais par le modèle.
    /// nil si le modèle cite une étape absente ou non vérifiée.
    public static func compose(_ template: String, results: [CalcStepResult]) -> String? {
        var byId: [String: Rational] = [:]
        for result in results where result.verified { byId[result.id] = result.value }
        var missing = false
        var output = template
        let pattern = try! NSRegularExpression(pattern: #"[\{]([A-Za-z][A-Za-z0-9_]{0,31})[\}]"#)
        let matches = pattern.matches(in: template, range: NSRange(template.startIndex..., in: template))
        for match in matches.reversed() {
            guard let range = Range(match.range, in: template),
                  let idRange = Range(match.range(at: 1), in: template) else { continue }
            let id = String(template[idRange])
            if let value = byId[id] {
                output.replaceSubrange(range, with: value.displayFrench())
            } else {
                missing = true
            }
        }
        return missing || output.isEmpty ? nil : output
    }

    // MARK: Masquage

    /// Remplace par `…` tout nombre du texte qui n'est ni un résultat vérifié,
    /// ni un nombre de la demande/du contexte, ni un petit entier structural,
    /// ni une date/heure. Retourne le texte masqué et le nombre de chiffres masqués.
    public static func mask(_ answer: String, allowed: [Rational]) -> (text: String, hidden: Int) {
        let nsrange = NSRange(answer.startIndex..., in: answer)
        let dateRanges = datePattern.matches(in: answer, range: nsrange).compactMap { Range($0.range, in: answer) }
        var blocked: [Range<String.Index>] = []
        for match in numberPattern.matches(in: answer, range: nsrange) {
            guard let range = Range(match.range, in: answer) else { continue }
            if dateRanges.contains(where: { $0.overlaps(range) }) { continue }
            let fragment = String(answer[range])
            let candidates = readings(fragment)
            guard !candidates.isEmpty else { continue }
            // Petits entiers structuraux (comptages, listes) — jamais des résultats.
            if fragment.allSatisfy({ $0 >= "0" && $0 <= "9" }),
               let first = candidates.first, first <= constants[10] { continue }
            let traceable = candidates.contains { candidate in
                allowed.contains { value in sameAsDisplayed(value, candidate) }
            }
            if !traceable { blocked.append(range) }
        }
        // Nombres en toutes lettres — SPEC 7.2 : un chiffre écrit en lettres ne
        // doit pas passer le masquage quand il est intraçable. Couverture bornée
        // au français usuel (0–999 999) ; la composition structurée rend ce
        // chemin marginal, mais il est fermé.
        for wordRange in untraceableNumberWords(in: answer, allowed: allowed, excluding: blocked) {
            blocked.append(wordRange)
        }
        var text = answer
        for range in blocked.sorted(by: { $0.lowerBound > $1.lowerBound }) { text.replaceSubrange(range, with: "…") }
        return (text, blocked.count)
    }

    /// Balaye les séquences de mots-nombres français ; chaque séquence reconnue
    /// dont la valeur n'est pas traçable est masquée. Les mots couverts par des
    /// plages déjà bloquées (chiffres) sont ignorés.
    private static func untraceableNumberWords(in answer: String, allowed: [Rational], excluding: [Range<String.Index>]) -> [Range<String.Index>] {
        let wordPattern = try! NSRegularExpression(pattern: #"[A-Za-zÀ-ÿ]+(?:-[A-Za-zÀ-ÿ]+)*"#)
        let matches = wordPattern.matches(in: answer, range: NSRange(answer.startIndex..., in: answer))
        let words = matches.compactMap { match -> (word: String, range: Range<String.Index>)? in
            guard let range = Range(match.range, in: answer) else { return nil }
            return (String(answer[range]), range)
        }
        var blocked: [Range<String.Index>] = []
        var index = 0
        while index < words.count {
            let remaining = words[index...].map(\.word)
            if let parsed = NumberWords.parseSequenceAny(remaining), parsed.consumed > 0 {
                let start = words[index].range.lowerBound
                let end = words[index + parsed.consumed - 1].range.upperBound
                let sequenceRange = start..<end
                // Jamais de masquage dans « un » article-like isolé hors contexte :
                // 0 et 1 sont des constantes de la liste blanche — traçables.
                let value = Rational(integer: BigInt(magnitude: BigUInt(UInt64(parsed.value)), negative: false))
                let traceable = allowed.contains { sameAsDisplayed($0, value) }
                    || constants.contains { $0 == value }
                if !traceable, !excluding.contains(where: { $0.overlaps(sequenceRange) }) {
                    blocked.append(sequenceRange)
                }
                index += parsed.consumed
            } else {
                index += 1
            }
        }
        return blocked
    }

    /// Le texte affiche des valeurs arrondies : la comparaison se fait à l'échelle
    /// du fragment, ou en cent fois plus grand (taux écrit en pourcent ou en fraction).
    private static func sameAsDisplayed(_ value: Rational, _ candidate: Rational) -> Bool {
        if value == candidate { return true }
        if value.magnitude == candidate.magnitude { return true }
        // Arrondi du résultat à l'échelle du candidat.
        let scale = decimalPlaces(of: candidate)
        if value.roundedHalfUp(places: scale) == candidate { return true }
        if (value * Rational(integer: BigInt(magnitude: BigUInt(100), negative: false))).roundedHalfUp(places: scale) == candidate { return true }
        return false
    }

    private static func decimalPlaces(of value: Rational) -> Int {
        var denominator = value.denominator
        var places = 0
        let ten = BigUInt(10)
        while (denominator % ten).isZero, places < 12 {
            denominator = denominator / ten
            places += 1
        }
        return denominator == BigUInt(1) ? places : 4
    }

    /// Issue de la vérification directe d'une expression saisie (`80*15/100`).
    /// Tout ce qui ressemble à un calcul aboutit ici — calculé, ou rejeté avec une
    /// raison mécanique. Jamais de bascule vers le modèle : une expression invalide
    /// est refusée honnêtement plutôt que confiée à l'IA.
    public enum DirectExpressionOutcome: Equatable {
        case notAnExpression
        case verified(expression: String, display: String, certificate: CalcCertificate?)
        case rejected(expression: String, reason: String)
    }

    /// Vérification directe de l'expression saisie par l'utilisateur (`80*15/100` ou
    /// `80*15/100 =`) : le calcul est évalué par le noyau, recoupé par le vérificateur,
    /// et la réponse est entièrement mécanique. `.notAnExpression` seulement si l'entrée
    /// ne ressemble pas à un calcul ; `.rejected` si elle y ressemble mais ne peut pas
    /// être calculée (expression mal formée, dimensions incompatibles, division par zéro).
    public static func verifyUserExpression(_ text: String) -> DirectExpressionOutcome {
        var expression = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if expression.hasSuffix("=") { expression = String(expression.dropLast()).trimmingCharacters(in: .whitespaces) }
        // Une lettre quelconque signifie langage naturel (« combien font 2+2 ? ») —
        // ce n'est pas une expression directe : le pipeline de schémas la traitera.
        // Sans lettre, c'est une expression pure : elle est calculée, ou refusée avec
        // sa raison mécanique — mais ne part jamais vers le modèle.
        guard !expression.isEmpty, expression.count <= CalcKernel.maxLength,
              expression.contains(where: { $0 >= "0" && $0 <= "9" }),
              expression.contains(where: { "+-*/^%()".contains($0) }),
              !expression.contains(where: { $0.isLetter }) else { return .notAnExpression }
        // Addition ou soustraction d'un pourcentage nu : dimensionnellement exact
        // (« 80+15% » = 80,15) mais presque toujours l'inverse de l'intention
        // (« 80 augmenté de 15 % » = 92). Ambiguïté refusée honnêtement — jamais
        // de lecture littérale présentée comme la réponse attendue.
        let nsRange = NSRange(expression.startIndex..., in: expression)
        if Self.percentAdditionPattern.firstMatch(in: expression, range: nsRange) != nil {
            return .rejected(expression: expression, reason: "l'addition d'un pourcentage nu est ambiguë — « 80+15% » peut valoir 80,15 (lecture littérale) ou 92 (augmentation de 15 %). Écrivez le calcul voulu : « 80*1.15 » ou « 80+0.15 »")
        }
        let kernel = CalcKernel()
        let verifier = CalcVerifierEngine()
        do {
            let kernelValue = try kernel.evaluate(expression)
            let verifierValue = try verifier.evaluate(expression)
            guard kernelValue == verifierValue else {
                return .rejected(expression: expression, reason: "le noyau et le vérificateur ne sont pas d'accord — par sécurité, aucun résultat n'est rendu")
            }
            let certificate = CalcCertificate(
                engine: "nomi-calc/1.1",
                steps: [CalcCertificate.CertificateStep(
                    id: "c1", expression: expression,
                    value: kernelValue.displayFrenchForCertificate(), unit: "", dimension: "")],
                grounding: "direct",
                verifier: "agree",
                status: "verified")
            return .verified(expression: expression, display: kernelValue.displayFrench(), certificate: certificate)
        } catch let error as CalcError {
            return .rejected(expression: expression, reason: error.userFacingReason)
        } catch {
            return .rejected(expression: expression, reason: "l'expression ne peut pas être évaluée mécaniquement")
        }
    }

    // MARK: Filtre d'affirmations de vérification (couche 2)

    /// Motifs figés de prétention de vérification ou d'exactitude en langage naturel.
    /// Un texte généré qui les contient sans certificat réel prétend à une preuve
    /// qui n'existe pas : la réponse est refusée, jamais affichée. Liste bornée et
    /// extensible — ce n'est pas de la compréhension, c'est une liste noire testable.
    /// Opérande pourcentage nu directement ajouté ou retranché à un nombre qui
    /// n'en est pas un — dans un sens comme dans l'autre.
    private static let percentAdditionPattern = try! NSRegularExpression(
        pattern: #"(?<![%\d.,])\d+(?:[.,]\d+)?\s*[+\u2212-]\s*\d+(?:[.,]\d+)?\s*%(?![\d.,%])|(?<![%\d.,])\d+(?:[.,]\d+)?\s*%\s*[+\u2212-]\s*\d+(?:[.,]\d+)?(?![\d.,%])"#)

    private static let verificationClaimPatterns: [String] = [
        "vérification effectuée",
        "calcul vérifié",
        "j'ai vérifié",
        "j’ai vérifié",
        "je peux vérifier",
        "le calcul est correct",
        "le calcul est exact",
        "le calcul est juste",
        "le résultat est correct",
        "le résultat est exact",
        "le résultat est vérifié",
        "résultat vérifié",
        "je confirme le calcul",
        "je confirme le résultat",
        "verification complete",
        "the calculation is correct",
        "the result is correct",
        "double-checked",
        "i have verified",
    ]

    /// Détecte une prétention de vérification/exactitude dans un texte généré.
    /// Les formes négatives honnêtes (« je ne peux pas vérifier ») ne correspondent
    /// pas aux motifs affirmatifs — elles passent.
    public static func containsVerificationClaim(_ text: String) -> Bool {
        let lowered = text.lowercased()
        return verificationClaimPatterns.contains { lowered.contains($0) }
    }

    // MARK: Calcul posé (audit utilisateur)

    /// Le calcul posé, affichable sous la réponse : une ligne par étape vérifiée.
    public static func posed(_ results: [CalcStepResult]) -> [String] {
        results.filter(\.verified).compactMap { result in
            guard let value = result.value else { return nil }
            return "\(result.id) = \(result.expression) = \(value.displayFrench()) \(result.unit)"
                .trimmingCharacters(in: .whitespaces)
        }
    }
}
