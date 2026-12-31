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

    func testDoneTasksAreIgnored() {
        let yesterday = calendar.date(byAdding: .day, value: -1, to: at(9))!
        let r = SuggestionEngine.evaluate(tasks: [task("Finie", due: yesterday, done: true)], focusHistory: [], paceRatio: nil, dayEndMinutes: 18*60, now: at(11), calendar: calendar)
        XCTAssertFalse(r.contains { $0.kind == .overdue })
    }
}
