using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using TORM.Generators;

using Xunit;

namespace TORM.Test.BuildTest;

/// <summary>使用真实引用程序集验证驱动识别，防止包缓存路径或相似名称生成无效注册。</summary>
public class ModuleInitializerGeneratorTests
{
    /// <summary>只向探针编译提供运行库，数据库引用由每个用例单独建立。</summary>
    private static readonly MetadataReference[] FrameworkReferences = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Where(static path => Path.GetDirectoryName(path) == Path.GetDirectoryName(typeof(object).Assembly.Location))
        .Select(static path => MetadataReference.CreateFromFile(path)).ToArray();

    /// <summary>引用身份准确匹配时，无论文件路径如何命名都生成可编译的对应注册。</summary>
    [Theory]
    [InlineData("Sqlite")]
    [InlineData("MySql")]
    [InlineData("PostgreSql")]
    [InlineData("SqlServer")]
    public void ExactAssemblyIdentity_GeneratesCompilableRegistration(string database)
    {
        var reference = CreateReference("TORM." + database, "renamed-driver.dll", $$"""
            namespace TORM;
            public enum DatabaseType { {{database}} }
            public sealed class {{database}}Provider { }
            public static class DbProviderFactory
            {
                public static void Register(DatabaseType type, System.Func<object> factory) { }
            }
            """);
        var (generated, output) = Run(reference);
        var source = Assert.Single(generated).ToString();
        Assert.Contains($"TORM.DatabaseType.{database}, static () => new TORM.{database}Provider()", source);
        Assert.Empty(output.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }

    /// <summary>包名只出现在路径或程序集名称的一部分时，不能注册不存在的数据库实现。</summary>
    [Theory]
    [InlineData("TORM.Sqlite.Extensions", "TORM.Sqlite.Extensions.dll")]
    [InlineData("OtherLibrary", "packages/TORM.MySql/OtherLibrary.dll")]
    [InlineData("CustomTORM.PostgreSql", "driver.dll")]
    public void SimilarNameOrPath_DoesNotGenerateRegistration(string assemblyName, string filePath)
    {
        var reference = CreateReference(assemblyName, filePath, "public sealed class SupportType { }");
        var (generated, output) = Run(reference);
        Assert.Empty(generated);
        Assert.Empty(output.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }

    /// <summary>将独立程序集写入内存并保留给编译器的文件路径，区分真实身份与显示名称。</summary>
    private static PortableExecutableReference CreateReference(string assemblyName, string filePath, string source)
    {
        var compilation = CSharpCompilation.Create(assemblyName, [CSharpSyntaxTree.ParseText(source)], FrameworkReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return MetadataReference.CreateFromImage(image.ToArray(), filePath: filePath);
    }

    /// <summary>通过生成器公开入口执行，并检查合并源码后的编译诊断。</summary>
    private static (IReadOnlyList<SyntaxTree> Generated, Compilation Output) Run(MetadataReference reference)
    {
        var compilation = CSharpCompilation.Create("Consumer", references: FrameworkReferences.Append(reference),
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new SqliteModuleInitIncrementalGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        Assert.Empty(diagnostics.Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        return (driver.GetRunResult().GeneratedTrees, output);
    }
}
