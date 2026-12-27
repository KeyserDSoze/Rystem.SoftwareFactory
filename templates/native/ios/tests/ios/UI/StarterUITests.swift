import XCTest

final class StarterUITests: XCTestCase {
    func testHome() {
        let app = XCUIApplication()
        app.launch()
        XCTAssertTrue(app.staticTexts["home-title"].waitForExistence(timeout: 10))
    }
}
