using Xunit;

namespace CrusaderWars.Tests.UnitMapper
{
    /// <summary>
    /// Collection definition disabling parallelization for all mapper-cache tests.
    /// The mapper caches, process CWD, Date/BattleState/ModOptions statics are
    /// process-wide; mapper tests must never run concurrently with each other.
    /// </summary>
    [CollectionDefinition("MapperCacheCollection", DisableParallelization = true)]
    public class MapperCacheCollection { }
}
