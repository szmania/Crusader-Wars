using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// General Information about an assembly is controlled through the following
// set of attributes. Change these attribute values to modify the information
// associated with an assembly.
[assembly: AssemblyDescription("")]
[assembly: AssemblyCopyright("Copyright © 2022")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
// Setting ComVisible to false makes the types in this assembly not visible
// to COM components.  If you need to access a type in this assembly from
// COM, set the ComVisible attribute to true on that type.
[assembly: ComVisible(false)]
// The following GUID is for the ID of the typelib if this project is exposed to COM
[assembly: Guid("4dbbcd93-9794-413e-ae59-fe8d68001588")]
// Allow CWUpdater to access internal types in CrusaderWars
[assembly: InternalsVisibleTo("CWUpdater")]
// Allow the xUnit test project to access internal types (e.g. UnitMappers_BETA) for cache testing.
[assembly: InternalsVisibleTo("CrusaderWars.Tests")]
// Allow the xUnit test project to observe internal mapper state (UnitMappers_BETA caches).
[assembly: InternalsVisibleTo("CrusaderWars.Tests")]
