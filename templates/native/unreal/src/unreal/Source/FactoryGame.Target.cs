using UnrealBuildTool;
using System.Collections.Generic;

public class FactoryGameTarget : TargetRules
{
    public FactoryGameTarget(TargetInfo Target) : base(Target)
    {
        Type = TargetType.Game;
        DefaultBuildSettings = BuildSettingsVersion.V5;
        ExtraModuleNames.Add("FactoryGame");
    }
}
