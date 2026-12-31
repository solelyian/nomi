import XCTest
@testable import NomiCore

/// Tests du pipeline déterministe — menaces du deterministic_calculation_system.md :
/// chiffres inventés, ancrage, composition mécanique, masquage des intraçables.
final class CalcPipelineTests: XCTestCase {

    private func rationals(_ texts: [String]) -> [Rational] {
        texts.compactMap { Rational(decimalLiteral: $0) }
    }

    // MARK: Lecture du plan

    func testParsesValidPlan() {
        let json = #"{"calculation": true, "steps": [{"id": "remise", "expr": "80*15/100", "unit": "€"}], "answer": "La remise est de {remise}."}"#
        let plan = CalcPipeline.parsePlan(json)
        XCTAssertTrue(plan.calculates)
        XCTAssertEqual(plan.steps.count, 1)
        XCTAssertEqual(plan.steps[0].id, "remise")
        XCTAssertEqual(plan.answer, "La remise est de {remise}.")
    }

    func testGarbageIsNotAPlan() {
        XCTAssertFalse(CalcPipeline.parsePlan("bonjour, pas de json ici").calculates)
        XCTAssertFalse(CalcPipeline.parsePlan("{invalid json").calculates)
        XCTAssertEqual(CalcPipeline.parsePlan(#"{"steps": "pas un tableau"}"#).steps.count, 0)
    }

    func testRejectsInvalidIdentifiers() {
        let json = #"{"steps": [{"id": "_mauvais", "expr": "1+1"}, {"id": "bon", "expr": "1+1"}], "answer": "x"}"#
        let plan = CalcPipeline.parsePlan(json)
        XCTAssertEqual(plan.steps.count, 1)
        XCTAssertEqual(plan.steps[0].id, "bon")
    }

    // MARK: Extraction et ancrage

    func testExtractsFrenchNumbers() {
        let numbers = CalcPipeline.extractNumbers("remise de 15% sur 80,50 € pour 1 250 articles")
        XCTAssertTrue(numbers.contains(Rational(decimalLiteral: "15")!))
        XCTAssertTrue(numbers.contains(Rational(decimalLiteral: "80.5")!))
        XCTAssertTrue(numbers.contains(Rational(decimalLiteral: "1250")!))
    }

    func testGroundingAcceptsRequestNumbersAndConstants() {
        let known = rationals(["80", "15"])
        XCTAssertTrue(CalcPipeline.isGrounded("80*15/100", known: known))
        XCTAssertTrue(CalcPipeline.isGrounded("80*0.15", known: known), "variante de taux 15/100")
        XCTAssertTrue(CalcPipeline.isGrounded("80*1.15", known: known), "variante 1+taux")
    }

    func testGroundingRejectsInventedNumbers() {
        let known = rationals(["80"])
        XCTAssertFalse(CalcPipeline.isGrounded("80*42", known: known), "42 n'est ni dans la demande ni admis")
        XCTAssertFalse(CalcPipeline.isGrounded("80*17/100", known: known), "17 inventé")
    }

    // MARK: Calcul recoupé

    func testRunVerifiesCorrectPlan() {
        let steps = [CalcPlanStep(id: "remise", expression: "80*15/100", unit: "€")]
        let results = CalcPipeline.run(steps, known: rationals(["80", "15"]))
        XCTAssertEqual(results.count, 1)
        XCTAssertTrue(results[0].verified)
        XCTAssertEqual(results[0].value, Rational(decimalLiteral: "12")!)
    }

    func testRunChainsStepsThroughIdentifiers() {
        let steps = [
            CalcPlanStep(id: "remise", expression: "80*15/100", unit: "€"),
            CalcPlanStep(id: "final", expression: "80-remise", unit: "€"),
        ]
        let results = CalcPipeline.run(steps, known: rationals(["80", "15"]))
        XCTAssertTrue(results.allSatisfy(\.verified))
        XCTAssertEqual(results[1].value, Rational(decimalLiteral: "68")!)
    }

    func testRunRejectsUngroundedAndBroken() {
        let invented = [CalcPlanStep(id: "x", expression: "80*42", unit: "")]
        XCTAssertFalse(CalcPipeline.run(invented, known: rationals(["80"]))[0].verified)
        let zeroDivision = [CalcPlanStep(id: "x", expression: "80/0", unit: "")]
        XCTAssertFalse(CalcPipeline.run(zeroDivision, known: rationals(["80"]))[0].verified)
    }

    // MARK: Composition mécanique

    func testComposeSubstitutesVerifiedValues() {
        let results = CalcPipeline.run(
            [CalcPlanStep(id: "remise", expression: "80*15/100", unit: "€")],
            known: rationals(["80", "15"]))
        let composed = CalcPipeline.compose("La remise est de {remise} €.", results: results)
        XCTAssertEqual(composed, "La remise est de 12 €.")
    }

    func testComposeFailsOnMissingStep() {
        let results = CalcPipeline.run(
            [CalcPlanStep(id: "remise", expression: "80*15/100", unit: "€")],
            known: rationals(["80", "15"]))
        XCTAssertNil(CalcPipeline.compose("total {inconnu}", results: results))
        XCTAssertNil(CalcPipeline.compose("", results: results))
    }

    // MARK: Masquage

    func testMaskHidesInventedNumbers() {
        let allowed = rationals(["68", "80", "15"])
        let masked = CalcPipeline.mask("Le total est 91 € pour 68 € remisés.", allowed: allowed)
        XCTAssertEqual(masked.hidden, 1)
        XCTAssertTrue(masked.text.contains("…"))
        XCTAssertTrue(masked.text.contains("68 €"))
    }

    func testMaskKeepsStructuralSmallIntsAndDates() {
        let masked = CalcPipeline.mask("En 3 étapes, rendez-vous le 12/05/2026 à 14h30.", allowed: [])
        XCTAssertEqual(masked.hidden, 0)
    }

    func testMaskAcceptsRoundedDisplay() {
        // 1/3 affiché arrondi 0,3333 : la comparaison à l'échelle du fragment doit passer.
        let third = Rational(numerator: BigInt(magnitude: BigUInt(1), negative: false), denominator: BigUInt(3))
        let masked = CalcPipeline.mask("Un tiers vaut environ 0,3333.", allowed: [third])
        XCTAssertEqual(masked.hidden, 0)
    }

    // MARK: Scénario bout en bout

    func testEndToEndRemise() {
        let question = "Quelle est la remise de 15% sur 80 € et le prix final ?"
        let plan = CalcPipeline.parsePlan(#"{"steps": [{"id": "remise", "expr": "80*15/100", "unit": "€"}, {"id": "final", "expr": "80-remise", "unit": "€"}], "answer": "La remise est de {remise} €, le prix final de {final} €."}"#)
        XCTAssertTrue(plan.calculates)
        let results = CalcPipeline.run(plan.steps, known: CalcPipeline.extractNumbers(question))
        XCTAssertTrue(results.allSatisfy(\.verified), "tout ancré dans la demande")
        let answer = CalcPipeline.compose(plan.answer, results: results)
        XCTAssertEqual(answer, "La remise est de 12 €, le prix final de 68 €.")
        let posed = CalcPipeline.posed(results)
        XCTAssertEqual(posed.count, 2)
        XCTAssertTrue(posed[0].contains("12"))
    }

    func testEndToEndInventedOperandsStayUnverified() {
        // Le modèle hallucine un taux de 20 % absent de la demande.
        let question = "Quelle est la remise de 15% sur 80 € ?"
        let plan = CalcPipeline.parsePlan(#"{"steps": [{"id": "remise", "expr": "80*20/100", "unit": "€"}], "answer": "{remise}"}"#)
        let results = CalcPipeline.run(plan.steps, known: CalcPipeline.extractNumbers(question))
        XCTAssertFalse(results[0].verified, "20 % est inventé : jamais vérifié")
        XCTAssertNil(CalcPipeline.compose(plan.answer, results: results))
    }
}

// MARK: — Masquage des nombres en toutes lettres (SPEC 7.2)
final class NumberWordsMaskTests: XCTestCase {
    private func rat(_ value: Int) -> Rational {
        Rational(integer: BigInt(magnitude: BigUInt(UInt64(value)), negative: false))
    }

    func testParseSimpleWords() {
        XCTAssertEqual(NumberWords.parse("soixante-huit"), 68)
        XCTAssertEqual(NumberWords.parse("quatre-vingt-douze"), 92)
        XCTAssertEqual(NumberWords.parse("vingt"), 20)
        XCTAssertEqual(NumberWords.parse("soixante-dix"), 70)
        XCTAssertEqual(NumberWords.parse("soixante-quinze"), 75)
        XCTAssertNil(NumberWords.parse("bonjour"))
    }

    func testParseSequences() {
        XCTAssertEqual(NumberWords.parseSequence(["deux", "cent", "quarante-deux"])?.value, 242)
        XCTAssertEqual(NumberWords.parseSequence(["mille", "deux", "cents"])?.value, 1200)
        XCTAssertEqual(NumberWords.parseSequence(["cent", "vingt"])?.value, 120)
    }

    func testMaskSpelledOutUntraceable() {
        let masked = CalcPipeline.mask("Le total est de soixante-huit euros.", allowed: [])
        XCTAssertTrue(masked.text.contains("…"), "le nombre en lettres intraçable est masqué : \(masked.text)")
        XCTAssertEqual(masked.hidden, 1)
    }

    func testMaskSpelledOutTraceablePasses() {
        let masked = CalcPipeline.mask("Le total est de soixante-huit euros.", allowed: [rat(68)])
        XCTAssertEqual(masked.hidden, 0)
        XCTAssertEqual(masked.text, "Le total est de soixante-huit euros.")
    }

    func testMaskSpelledOutConstantsPass() {
        // 0-10 sont des constantes structurelles — traçables sans provenance.
        let masked = CalcPipeline.mask("Il y a trois étapes.", allowed: [])
        XCTAssertEqual(masked.hidden, 0)
    }
}

// MARK: — Masquage des nombres en lettres anglaises
final class EnglishNumberWordsMaskTests: XCTestCase {
    private func rat(_ value: Int) -> Rational {
        Rational(integer: BigInt(magnitude: BigUInt(UInt64(value)), negative: false))
    }

    func testParseEnglishWords() {
        XCTAssertEqual(NumberWords.parseSequenceAny(["sixty-eight"])?.value, 68)
        XCTAssertEqual(NumberWords.parseSequenceAny(["one", "hundred", "twenty"])?.value, 120)
        XCTAssertEqual(NumberWords.parseSequenceAny(["two", "thousand", "three", "hundred"])?.value, 2300)
        XCTAssertEqual(NumberWords.parseSequenceAny(["ninety-two"])?.value, 92)
        XCTAssertEqual(NumberWords.parseSequenceAny(["two", "hundred", "and", "forty-two"])?.value, 242)
        XCTAssertNil(NumberWords.parseSequenceAny(["hello"]))
    }

    func testMaskEnglishUntraceable() {
        let masked = CalcPipeline.mask("The total is sixty-eight euros.", allowed: [])
        XCTAssertEqual(masked.hidden, 1)
        XCTAssertTrue(masked.text.contains("…"))
    }

    func testMaskEnglishTraceablePasses() {
        let masked = CalcPipeline.mask("The total is sixty-eight euros.", allowed: [rat(68)])
        XCTAssertEqual(masked.hidden, 0)
    }

    func testMixedLanguageMasking() {
        let masked = CalcPipeline.mask("Soit soixante-huit ou ninety-two.", allowed: [rat(68)])
        XCTAssertEqual(masked.hidden, 1, "seul le nombre intraçable est masqué")
    }
}

// MARK: — Strate 4 : friction adaptative
final class SchemaFrictionTests: XCTestCase {
    private func rat(_ value: Int) -> Rational {
        Rational(integer: BigInt(magnitude: BigUInt(UInt64(value)), negative: false))
    }
    private func rat(_ num: Int, _ den: Int) -> Rational {
        Rational(numerator: BigInt(magnitude: BigUInt(UInt64(num)), negative: false),
                 denominator: BigUInt(UInt64(den)))
    }

    private func plan(_ slots: [String: Rational]) -> CalcPipeline.SchemaPlan {
        CalcPipeline.SchemaPlan(schema: "remise", slots: slots, answer: "réponse")
    }

    func testMissingSlotFriction() {
        let friction = CalcPipeline.analyzeSchemaFriction(plan(["prix": rat(80)]), known: [rat(80)])
        guard case let .missingSlots(schema, missing)? = friction else {
            return XCTFail("friction manquante attendue, obtenu \(String(describing: friction))")
        }
        XCTAssertEqual(schema, "remise")
        XCTAssertEqual(missing, ["taux"])
        XCTAssertTrue(friction!.question.contains("le taux"), "la question nomme le slot : \(friction!.question)")
    }

    func testUngroundedSlotFriction() {
        // taux 0,55 n'est pas traçable — le modèle a inventé un nombre
        let friction = CalcPipeline.analyzeSchemaFriction(
            plan(["prix": rat(80), "taux": rat(55, 100)]), known: [rat(80)])
        guard case let .ungroundedSlots(_, names)? = friction else {
            return XCTFail("friction intraçable attendue, obtenu \(String(describing: friction))")
        }
        XCTAssertEqual(names, ["taux"])
    }

    func testValidPlanHasNoFriction() {
        let friction = CalcPipeline.analyzeSchemaFriction(
            plan(["prix": rat(80), "taux": rat(15, 100)]), known: [rat(80), rat(15)])
        XCTAssertNil(friction)
    }

    func testInvariantViolationFriction() {
        // taux 1,5 viole l'invariant ∈ [0,1] — classification probablement fausse
        let friction = CalcPipeline.analyzeSchemaFriction(
            plan(["prix": rat(80), "taux": rat(3, 2)]), known: [rat(80), rat(150)])
        guard case .invariantViolation? = friction else {
            return XCTFail("friction d'invariant attendue, obtenu \(String(describing: friction))")
        }
    }

    func testPureNoiseIsNotFriction() {
        // rien d'ancré : pas de prise réelle sur la demande, pas de friction
        let friction = CalcPipeline.analyzeSchemaFriction(
            plan(["prix": rat(45), "taux": rat(55, 100)]), known: [rat(80)])
        XCTAssertNil(friction)
    }

    // MARK: — Expressions directes : jamais de bascule vers l'IA

    func testDirectExpressionVerified() {
        guard case .verified(let expression, let display, let certificate) = CalcPipeline.verifyUserExpression("80*15/100") else {
            return XCTFail("expression vérifiée attendue")
        }
        XCTAssertEqual(expression, "80*15/100")
        XCTAssertEqual(display, "12")
        XCTAssertNotNil(certificate)
    }

    func testDirectExpressionWithTrailingEquals() {
        guard case .verified = CalcPipeline.verifyUserExpression("2+2 =") else {
            return XCTFail("expression avec « = » final vérifiée attendue")
        }
    }

    func testDivisionByZeroIsRejectedNotFallingBackToAI() {
        guard case .rejected(_, let reason) = CalcPipeline.verifyUserExpression("1/0") else {
            return XCTFail("rejet attendu pour la division par zéro")
        }
        XCTAssertTrue(reason.contains("zéro"), "raison inattendue : \(reason)")
    }

    func testMalformedExpressionIsRejected() {
        guard case .rejected = CalcPipeline.verifyUserExpression("2+") else {
            return XCTFail("rejet attendu pour une expression mal formée")
        }
    }

    func testNaturalLanguageWithNumbersIsNotAnExpression() {
        // « combien font 2+2 ? » relève du pipeline de schémas, pas du rejet mécanique
        guard case .notAnExpression = CalcPipeline.verifyUserExpression("combien font 2+2 ?") else {
            return XCTFail("le langage naturel ne doit pas être traité comme une expression directe")
        }
    }

    func testPlainTextIsNotAnExpression() {
        guard case .notAnExpression = CalcPipeline.verifyUserExpression("envoyer le compte rendu demain") else {
            return XCTFail("du texte simple ne doit pas être une expression")
        }
    }

    func testDimensionalMismatchIsRejected() {
        // additionner des euros et un pourcentage nu est dimensionnellement invalide —
        // rejet mécanique, jamais l'IA
        let outcome = CalcPipeline.verifyUserExpression("80€+15%")
        guard case .rejected = outcome else {
            return XCTFail("rejet attendu pour dimensions incompatibles, obtenu \(outcome)")
        }
    }

    // MARK: — Filtre d'affirmations de vérification (couche 2)

    func testFabricatedVerificationClaimDetected() {
        // le mensonge observé en production : « Vérification effectuée. »
        XCTAssertTrue(CalcPipeline.containsVerificationClaim("Oui, je peux vérifier le calcul. Vérification effectuée."))
    }

    func testResultCorrectnessClaimDetected() {
        XCTAssertTrue(CalcPipeline.containsVerificationClaim("Le résultat est correct."))
        XCTAssertTrue(CalcPipeline.containsVerificationClaim("J'ai vérifié, le calcul est exact."))
    }

    func testHonestInabilityPasses() {
        // les formes négatives honnêtes ne sont pas des prétentions
        XCTAssertFalse(CalcPipeline.containsVerificationClaim("Je ne peux pas vérifier cela moi-même."))
        XCTAssertFalse(CalcPipeline.containsVerificationClaim("Je ne peux pas le vérifier, désolé."))
    }

    func testNormalConversationPasses() {
        XCTAssertFalse(CalcPipeline.containsVerificationClaim("Voici trois idées pour organiser ta journée de révision."))
        XCTAssertFalse(CalcPipeline.containsVerificationClaim("La variance mesure la dispersion autour de la moyenne."))
    }

    // MARK: — Pourcentage nu en addition (ambiguïté refusée)

    func testNakedPercentAdditionIsRejected() {
        let outcome = CalcPipeline.verifyUserExpression("80+15%")
        guard case .rejected(_, let reason) = outcome else {
            return XCTFail("rejet attendu pour pourcentage nu en addition, obtenu \(outcome)")
        }
        XCTAssertTrue(reason.contains("ambiguë"))
    }

    func testNakedPercentSubtractionIsRejected() {
        guard case .rejected = CalcPipeline.verifyUserExpression("100-15%") else {
            return XCTFail("rejet attendu pour pourcentage nu en soustraction")
        }
    }

    func testExplicitScalingIsVerified() {
        // la forme sans ambiguïté reste calculée exactement
        guard case .verified(_, let display, _) = CalcPipeline.verifyUserExpression("80*1.15") else {
            return XCTFail("80*1.15 doit rester vérifié")
        }
        XCTAssertEqual(display, "92")
    }

    func testPercentMultiplicationIsVerified() {
        // la multiplication d'un pourcentage n'est pas ambiguë : 15% de 80
        guard case .verified = CalcPipeline.verifyUserExpression("80*15%") else {
            return XCTFail("80*15% doit rester vérifié")
        }
    }
}



