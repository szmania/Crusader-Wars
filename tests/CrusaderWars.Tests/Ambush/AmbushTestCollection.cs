using Xunit;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171: all ambush test classes that mutate the shared statics
    /// (BattleState.*, Deployments.* ambush fields, CK3LogData modifiers) must run
    /// serially - xUnit runs classes in parallel by default, and parallel mutation of
    /// these statics causes flaky cross-class failures (observed: ClearBattleState
    /// resetting AmbushSide mid-assert in another class's test).
    /// </summary>
    [CollectionDefinition(nameof(AmbushStaticsCollection))]
    public class AmbushStaticsCollection { }
}
