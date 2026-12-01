using Limbo.Umbraco.BorgerDk.Api;
using Limbo.Umbraco.BorgerDk.Caching;
using Limbo.Umbraco.BorgerDk.Manifests;
using Limbo.Umbraco.BorgerDk.NotificationHandlers;
using Limbo.Umbraco.BorgerDk.Notifications;
using Limbo.Umbraco.BorgerDk.Scheduling;
using Limbo.Umbraco.Tasks.Composing;
using Microsoft.Extensions.DependencyInjection;
using Skybrud.Essentials.Umbraco.Composing;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

#pragma warning disable 1591

namespace Limbo.Umbraco.BorgerDk.Composers;

public class BorgerDkComposer : IComposer {

    public void Compose(IUmbracoBuilder builder) {

        // Register services
        builder.Services
            .AddTransient<BorgerDkService>()
            .AddSingleton<BorgerDkCache>()
            .AddSingleton<BorgerDkImportTaskSettings>()
            .AddHostedService<BorgerDkImportTask>();

        // Register cache refresher
        builder.CacheRefreshers()
            .Add<BorgerDkCacheRefresher>();

        // Register notifications
        builder
            .AddNotificationHandler<BorgerDkArticleUpdatedNotification, BorgerDkArticleUpdatedHandler>();





        builder.AddPackageManifestReader<BorgerDkPackageManifestReader>();


        builder.Services.ConfigureOptions<BorgerDkSwaggerGenOptions>();


        builder
            .LimboTasks()
            .AddPackage(BorgerDkTasks.Package)
            .AddTask(BorgerDkTasks.UpdateArticles);

    }

}