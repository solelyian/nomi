import XCTest
@testable import NomiCore

final class SuggestionsTests: XCTestCase {
    private var calendar: Calendar {
        var c = Calendar(identifier: .gregorian)
        c.timeZone = TimeZone(identifier: "Europe/Paris")!
        return c
    }

    private func at(_ hour: Int, _ minute: Int = 0) -> Date {
        var c = calendar.dateComponents([.year, .month, .day], from: .now)
        c.hour = hour; c.minute = minute
        return calendar.date(from: c)!
    }

    private func task(_ title: String, due: Date? = nil, estimate: Int? = nil, done: Bool = false) -> WorkTask {
        var t = WorkTask(title: title, dueDate: due, estimateMinutes: estimate)
        if done { t.column = .done }
        return t
    }

    func testR1DeadlineTodaySuggestsOnce() {
        let tasks = [task("Envoyer le CR", due: at(9)), task("Autre", due: at(10))]
        let r = SuggestionEngine.evaluate(tasks: tasks, focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(11), calendar: calendar)
        XCTAssertEqual(r.filter { $0.kind == .deadlineNear }.count, 1)
        XCTAssertEqual(r.first?.taskTitle, "Envoyer le CR")
    }

    func testR2Overdue() {
        let yesterday = calendar.date(byAdding: .day, value: -1, to: at(9))!
        let r = SuggestionEngine.evaluate(tasks: [task("Vieille", due: yesterday)], focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(11), calendar: calendar)
        XCTAssertTrue(r.contains { $0.kind == .overdue })
    }

    func testR3Groupable() {
        let tasks = (1...3).map { task("Petite \($0)", estimate: 20) }
        let r = SuggestionEngine.evaluate(tasks: tasks, focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(11), calendar: calendar)
        XCTAssertTrue(r.contains { $0.kind == .groupableFocus })
    }

    func testR4PaceOnlyWhenFranklyOptimistic() {
        let slow = SuggestionEngine.evaluate(tasks: [], focusHistory: [], paceRatio: 1.5, dayEndMinutes: 18*60, now: at(11), calendar: calendar)
        XCTAssertTrue(slow.contains { $0.kind == .paceMeasured })
        let fine = SuggestionEngine.evaluate(tasks: [], focusHistory: [], paceRatio: 1.1, dayEndMinutes: 18*60, now: at(11), calendar: calendar)
        XCTAssertFalse(fine.contains { $0.kind == .paceMeasured })
    }

    func testR5EndOfDayOnlyWithinTwoHours() {
        let tasks = [task("Reste")]
        let at1630 = SuggestionEngine.evaluate(tasks: tasks, focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(16, 30), calendar: calendar)
        XCTAssertTrue(at1630.contains { $0.kind == .endOfDayReview })
        let at11 = SuggestionEngine.evaluate(tasks: tasks, focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(11), calendar: calendar)
        XCTAssertFalse(at11.contains { $0.kind == .endOfDayReview })
    }

    func testNoDataMeansNoInvention() {
        let r = SuggestionEngine.evaluate(tasks: [], focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(23), calendar: calendar)
        XCTAssertTrue(r.isEmpty)
    }

    func testR6Overload() {
        // 3 taches de 90 min pour 2 h restantes -> surcharge
        let tasks = (1...3).map { task("Lourde \($0)", estimate: 90) }
        let r = SuggestionEngine.evaluate(tasks: tasks, focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(16), calendar: calendar)
        XCTAssertTrue(r.contains { $0.kind == .overload })
        // une seule tache -> pas de surcharge (la regle exige plusieurs taches)
        let one = SuggestionEngine.evaluate(tasks: [task("Seule", estimate: 90)], focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(16), calendar: calendar)
        XCTAssertFalse(one.contains { $0.kind == .overload })
    }

    func testR6RespectsMeasuredPace() {
        // 2x45 min tiennent dans 2h a rythme 1, pas a rythme 2
        let tasks = [task("A", estimate: 45), task("B", estimate: 45)]
        let calm = SuggestionEngine.evaluate(tasks: tasks, focusHistory: [], paceRatio: 1.0, dayEndMinutes: 18*60, now: at(16), calendar: calendar)
        XCTAssertFalse(calm.contains { $0.kind == .overload })
        let slow = SuggestionEngine.evaluate(tasks: tasks, focusHistory: [], paceRatio: 2.2, dayEndMinutes: 18*60, now: at(16), calendar: calendar)
        XCTAssertTrue(slow.contains { $0.kind == .overload })
    }

    func testR7Split() {
        let r = SuggestionEngine.evaluate(tasks: [task("Enorme", estimate: 150)], focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(9), calendar: calendar)
        XCTAssertTrue(r.contains { $0.kind == .split })
        let small = SuggestionEngine.evaluate(tasks: [task("Normale", estimate: 60)], focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(9), calendar: calendar)
        XCTAssertFalse(small.contains { $0.kind == .split })
    }

    func testDoneTasksAreIgnored() {
        let yesterday = calendar.date(byAdding: .day, value: -1, to: at(9))!
        let r = SuggestionEngine.evaluate(tasks: [task("Finie", due: yesterday, done: true)], focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(11), calendar: calendar)
        XCTAssertFalse(r.contains { $0.kind == .overdue })
    }
}
