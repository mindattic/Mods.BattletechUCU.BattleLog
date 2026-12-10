using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Mono.Cecil;
using NUnit.Framework;

/// <summary>Checks against the built mod and UCU's Assembly-CSharp.dll (ignored when either is missing).</summary>
public class GameFileTests
{
    static readonly string Root = FindRoot();
    static string ModDll => Environment.GetEnvironmentVariable("MOD_DLL") ?? Path.Combine(Root, "bin", "Release", "Mods.BattletechUCU.MechCommander.BattleLog.dll");
    static string GameDll => Path.Combine(Environment.GetEnvironmentVariable("UCU_DIR") ?? @"D:\Games\Steam\steamapps\common\BATTLETECH-UCU", "BattleTech_Data", "Managed", "Assembly-CSharp.dll");

    static string FindRoot()
    {
        string d = AppContext.BaseDirectory;
        while (d != null && !File.Exists(Path.Combine(d, "mod.json"))) d = Path.GetDirectoryName(d);
        return d ?? AppContext.BaseDirectory;
    }

    static ModuleDefinition Read(string path)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(GameDll));
        string modTek = Path.Combine(Path.GetDirectoryName(GameDll), "..", "..", "Mods", "ModTek", "lib");
        if (Directory.Exists(modTek)) resolver.AddSearchDirectory(modTek);
        return ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver });
    }

    [SetUp]
    public void NeedsFiles()
    {
        if (!File.Exists(ModDll)) Assert.Ignore("built mod not found at " + ModDll);
        if (!File.Exists(GameDll)) Assert.Ignore("UCU's Assembly-CSharp.dll not found (set UCU_DIR)");
    }

    /// <summary>Every [HarmonyPatch(typeof(T), "Method")] names a method UCU has.</summary>
    [Test]
    public void EveryPatchTargetExists()
    {
        ModuleDefinition mod = Read(ModDll), game = Read(GameDll);
        int checkedCount = 0;
        foreach (TypeDefinition t in mod.Types.SelectMany(x => new[] { x }.Concat(x.NestedTypes)))
        {
            CustomAttribute a = t.CustomAttributes.FirstOrDefault(c => c.AttributeType.Name == "HarmonyPatch");
            if (a == null || a.ConstructorArguments.Count < 2) continue;
            var typeRef = (TypeReference)a.ConstructorArguments[0].Value;
            string method = (string)a.ConstructorArguments[1].Value;
            TypeDefinition target = game.GetType(typeRef.FullName);
            Assert.That(target, Is.Not.Null, t.Name + ": " + typeRef.FullName);
            Assert.That(target.Methods.Any(m => m.Name == method), Is.True, t.Name + ": " + typeRef.FullName + "." + method);
            checkedCount++;
        }
        Assert.That(checkedCount, Is.GreaterThanOrEqualTo(3));
        foreach (string damaged in new[] { "BattleTech.Mech", "BattleTech.Vehicle", "BattleTech.Turret", "BattleTech.Building" })
            Assert.That(game.GetType(damaged).Methods.Any(m => m.Name == "TakeWeaponDamage"), Is.True, damaged);
    }

    /// <summary>The link other MechCommander mods use (SeamlessCoop's BattleLogBridge finds it by name): keep it exactly.</summary>
    [Test]
    public void ApiContractIsUnchanged()
    {
        TypeDefinition api = Read(ModDll).GetType("Mods.BattletechUCU.MechCommander.BattleLog.BattleLogApi");
        Assert.That(api, Is.Not.Null);
        string Sig(string name) => string.Join(";", api.Methods.Where(m => m.Name == name && m.IsPublic && m.IsStatic)
            .Select(m => string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName))));
        Assert.That(Sig("SetPlayerNames"), Is.EqualTo("System.String,System.Func`2<System.Object,System.String>"));
        Assert.That(Sig("SetPlayerColours"), Is.EqualTo("System.String,System.Func`2<System.Object,System.String>"));
        Assert.That(Sig("Post"), Is.EqualTo("System.String,System.String"));
    }

    [Test]
    public void VersionsAgreeAndTheZipIsThisBuild()
    {
        string version = File.ReadAllLines(Path.Combine(Root, "TARGET_VERSION.txt"))[0].Trim();
        Assert.That(File.ReadAllText(Path.Combine(Root, "mod.json")), Does.Contain("\"Version\": \"" + version + "\""));
        string[] zips = Directory.GetFiles(Path.Combine(Root, "dist"), "*.zip").Select(Path.GetFileName).ToArray();
        Assert.That(zips, Is.EqualTo(new[] { "MechCommander.BattleLog." + version + ".zip" }), "dist holds only MechCommander.BattleLog.<UCU>.zip");
        using var zip = ZipFile.OpenRead(Path.Combine(Root, "dist", zips[0]));
        Assert.That(zip.Entries.Select(e => e.FullName).OrderBy(n => n), Is.EqualTo(new[]
        {
            "Mods.BattletechUCU.MechCommander.BattleLog/Mods.BattletechUCU.MechCommander.BattleLog.dll",
            "Mods.BattletechUCU.MechCommander.BattleLog/mod.json",
        }));
    }
}
