using Limbo.Umbraco.Tasks.Models.Definitions;

using static Limbo.Umbraco.BorgerDk.BorgerDkPackage;

namespace Limbo.Umbraco.BorgerDk;

public class BorgerDkTasks {

    public static readonly PackageDefinition Package = new() {
        Alias = Alias,
        Name = "Borger.dk",
        Version = InformationalVersion,
        Assembly = typeof(BorgerDkTasks).Assembly
    };

    public static readonly TaskDefinition UpdateArticles = new(Package, nameof(UpdateArticles), "Update articles");

}