import XCTest
@testable import NomiCore

final class ReadableNumbersTests: XCTestCase {
    private let day = DayStructure.default
    private var calendar: Calendar {
        var cal = Calendar(identifier: .gregorian)
        cal.timeZone = TimeZone(identifier: "Europe/Paris")!
        return cal
    }

    private func at(_ hour: Int, _ minute: Int, on base: Date) -> Date {
        var cal = calendar
        let start = cal.startOfDay(for: base)
        return cal.date(byAdding: .minute, value: hour * 60 + minute, to: start)!
    }

    private var noon: Date {
        var cal = calendar
        cal.timeZone = TimeZone(identifier: "Europe/Paris")!
        return cal.date(from: DateComponents(year: 2026, month: 12, day: 31, hour: 12, minute: 0))!
    }

    func testFiguresNeverChanges() {
        XCTAssertEqual(ReadableNumbers.duration(minutes: 45, mode: .figures), "45 min")
        XCTAssertEqual(ReadableNumbers.duration(minutes: 60, mode: .figures), "1 h")
        XCTAssertEqual(ReadableNumbers.duration(minutes: 90, mode: .figures), "1 h 30")
    }

    func testWordsDuration() {
        XCTAssertEqual(ReadableNumbers.duration(minutes: 45, mode: .words), "un moment moyen")
        XCTAssertEqual(ReadableNumbers.duration(minutes: 15, mode: .words), "un petit moment")
        XCTAssertEqual(ReadableNumbers.duration(minutes: 5, mode: .words), "un tout petit moment")
    }

    func testProportionsDuration() {
        XCTAssertEqual(ReadableNumbers.duration(minutes: 15, mode: .proportions), "un quart d'heure")
        XCTAssertEqual(ReadableNumbers.duration(minutes: 30, mode: .proportions), "une demi-heure")
        XCTAssertEqual(ReadableNumbers.duration(minutes: 60, mode: .proportions), "une heure")
    }

    func testFraction() {
        XCTAssertEqual(ReadableNumbers.fraction(0.15), "une petite part")
        XCTAssertEqual(ReadableNumbers.fraction(0.25), "environ un quart")
        XCTAssertEqual(ReadableNumbers.fraction(0.5), "environ la moitié")
        XCTAssertEqual(ReadableNumbers.fraction(0.75), "environ trois quarts")
    }

    func testClockLandmarks() {
        let now = noon
        // 13h45 avec déjeuner 12h30-13h30 → juste après le déjeuner
        XCTAssertEqual(ReadableNumbers.clock(at(13, 45, on: now), now: now, mode: .words, day: day, calendar: calendar), "juste après le déjeuner")
        // 16h00 → après-midi, share = (960-810)/(1080-810) = 0.55 → au milieu
        XCTAssertEqual(ReadableNumbers.clock(at(16, 0, on: now), now: now, mode: .words, day: day, calendar: calendar), "au milieu de l'après-midi")
        // maintenant
        XCTAssertEqual(ReadableNumbers.clock(now, now: now, mode: .words, day: day, calendar: calendar), "maintenant")
    }

    func testClockFiguresKeepsExact() {
        let now = noon
        let rendered = ReadableNumbers.clock(at(14, 30, on: now), now: now, mode: .figures, day: day, calendar: calendar)
        XCTAssertEqual(rendered, "14h30")
    }

    func testClockProportions() {
        let now = noon
        // 16h00 share 0.55 → round(2.2)=2 → à la moitié
        XCTAssertEqual(ReadableNumbers.clock(at(16, 0, on: now), now: now, mode: .proportions, day: day, calendar: calendar), "à la moitié de l'après-midi")
    }

    func testPace() {
        XCTAssertEqual(ReadableNumbers.pace(0.7), "plus vite que prévu")
        XCTAssertEqual(ReadableNumbers.pace(1.0), "dans les temps")
        XCTAssertEqual(ReadableNumbers.pace(1.3), "un peu plus longtemps que prévu")
        XCTAssertEqual(ReadableNumbers.pace(2.0), "bien plus longtemps que prévu")
    }

    func testDayStructureValidity() {
        XCTAssertTrue(DayStructure.default.isValid)
        XCTAssertFalse(DayStructure(startMinutes: 700, lunchStartMinutes: 600, lunchEndMinutes: 800, endMinutes: 1080).isValid)
    }
}
