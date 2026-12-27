package org.rystem.factory

import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.compose.ui.test.onNodeWithText
import org.junit.Rule
import org.junit.Test

class StarterUiTest {
    @get:Rule val compose = createAndroidComposeRule<MainActivity>()
    @Test fun home() { compose.onNodeWithText("Factory App").assertExists() }
}
