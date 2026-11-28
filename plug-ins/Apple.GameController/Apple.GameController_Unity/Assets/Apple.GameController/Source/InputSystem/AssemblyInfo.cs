using UnityEngine.Scripting;

// Keep this assembly in player builds even though nothing references a type in it.
//
// Its entire contribution is two [RuntimeInitializeOnLoadMethod] registrations -- the Input System controller backend
// and the on-screen control sink and touch source. No type here is named by any other assembly, so the managed linker
// drops the whole assembly, and both registrations silently do not happen. The failure is invisible: the assembly is
// still compiled, still listed in ScriptingAssemblies.json, and its initializers are still listed in
// RuntimeInitializeOnLoads.json, so nothing warns. What a player sees is on-screen controls that draw but never
// respond, and, on platforms without the Apple native backend, no controllers at all.
//
// asmdef autoReferenced does not help. It only makes the predefined assemblies reference this one at compile time,
// which is not a use of any type, so the linker strips it regardless -- and in a project whose own code lives in
// asmdefs there is not even a compile-time reference.
//
// A hard reference from Apple.GameController.VirtualControls would also create the edge, but this assembly is gated by
// defineConstraints on APPLE_GC_INPUT_SYSTEM and does not exist at all without the Input System package, so anything
// referencing it would fail to compile for projects that do not have the package.
[assembly: AlwaysLinkAssembly]
