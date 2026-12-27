using UnrealBuildTool;
using System.Collections.Generic;

public class FactoryGameEditorTarget : TargetRules
{
    public FactoryGameEditorTarget(TargetInfo Target) : base(Target)
    {
        Type = TargetType.Editor;
        DefaultBuildSettings = BuildSettingsVersion.V5;
        ExtraModuleNames.Add("FactoryGame");
    }
}
