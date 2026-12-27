#include "Misc/AutomationTest.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FFactoryStarterTest, "Project.Factory.Starter",
    EAutomationTestFlags::EditorContext | EAutomationTestFlags::EngineFilter)
bool FFactoryStarterTest::RunTest(const FString& Parameters)
{
    TestTrue(TEXT("Starter"), true);
    return true;
}
