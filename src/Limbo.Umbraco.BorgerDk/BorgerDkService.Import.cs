using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Limbo.Integrations.BorgerDk;
using Limbo.Umbraco.BorgerDk.Models;
using Limbo.Umbraco.BorgerDk.Models.Import;
using Limbo.Umbraco.Tasks.Models;
using Limbo.Umbraco.Tasks.Models.Import;
using Microsoft.Extensions.Logging;
using Skybrud.Essentials.Strings;
using Skybrud.Essentials.Strings.Extensions;

namespace Limbo.Umbraco.BorgerDk;

public partial class BorgerDkService {

    /// <summary>
    /// Starts a new import from the Borger.dk web services. The method will pull an article list of each web
    /// service, and then only update the articles that are already in our local database, but has a newer version
    /// in the web service.
    /// </summary>
    /// <returns>An instance of <see cref="BorgerDkImportResult"/> representing the result of the import.</returns>
    public BorgerDkImportResult Import() {

        ImportTask job = new() { Name = "Importing articles from the Borger.dk web services" };

        job.Start();

        FetchArticleList(job, out Dictionary<string, BorgerDkArticleDescription> fromApi);
        FetchArticlesFromDatabase(job, out IReadOnlyList<BorgerDkArticleDto>? fromDb);
        SynchronizeArticles(job, fromApi, fromDb ?? []);

        job.Completed();

        return new BorgerDkImportResult(job);

    }

    private void FetchArticleList(ImportTask job, out Dictionary<string, BorgerDkArticleDescription> articles) {

        TaskItem task = job.AddTask("Fetching article list from Borger.dk").Start();

        articles = new Dictionary<string, BorgerDkArticleDescription>();

        foreach (BorgerDkEndpoint endpoint in BorgerDkEndpoint.Values) {

            TaskItem endpointTask = task.AddTask($"Fetching articles from <code>{endpoint.Domain}</code>").Start();

            try {

                // Initialize a new service instance for the endpoint
                BorgerDkHttpService borgerdk = new(endpoint);

                // Fetch the article list
                IReadOnlyList<BorgerDkArticleDescription> list = borgerdk.GetArticleList();

                // Add the articles to the dictionary
                foreach (BorgerDkArticleDescription row in list) {
                    articles.Add(endpoint.Domain + "_" + row.Id, row);
                }

                endpointTask
                    .AppendToMessage($"Found {list.Count} articles")
                    .Completed();

            } catch (Exception ex) {

                _logger.LogError(ex, "Failed fetching articles for endpoint {Endpoint}.", endpoint.Domain);

                endpointTask.Failed(ex);

                break;

            }

        }

        task.Completed();

    }

    private void FetchArticlesFromDatabase(ImportTask job, [NotNullWhen(true)] out IReadOnlyList<BorgerDkArticleDto>? result) {

        result = null;

        // Initialize a new sub-task
        TaskItem task = job.AddTask("Fetching existing articles from the database");

        // If the job has already failed, we don't need to continue
        if (job.Status is TaskStatus.Failed) {
            task.Failed();
            return;
        }

        // Start measuring the time it takes to fetch the articles
        task.Start();

        try {

            result = GetAllArticleDtos();

            task.AppendToMessage($"Found {result.Count} {StringUtils.ToPlural("article", result.Count)}").Completed();

        } catch (Exception ex) {

            _logger.LogError(ex, "Failed fetching existing articles for the database.");

            task.Failed(ex);

        }

    }

    private void SynchronizeArticles(ImportTask job, Dictionary<string, BorgerDkArticleDescription> fromApi, IReadOnlyList<BorgerDkArticleDto> fromDb) {

        // Initialize a new sub-task
        TaskItem task = job.AddTask("Synchronizing articles").Start();

        // If the job has already failed, we don't need to continue
        if (job.Status is TaskStatus.Failed) {
            task.Failed();
            return;
        }

        // Start measuring the time it takes to synchronize the articles
        task.Start();

        int updated = 0;
        int skipped = 0;

        foreach (BorgerDkArticleDto dto in fromDb) {

            TaskItem articleTask = task.AddTask($"Synchronizing article with unique ID <code>{dto.Id}</code>").Start();

            try {

                if (fromApi.TryGetValue(dto.Domain + "_" + dto.ArticleId, out var value)) {

                    if (value.UpdateDate > dto.UpdateDate) {

                        TaskItem fetchTask = articleTask.AddTask("Fetching article content from web service").Start();

                        BorgerDkArticle article;

                        try {

                            // Get the endpoint from the domain
                            BorgerDkEndpoint? endpoint = BorgerDkEndpoint.GetFromDomain(dto.Domain);
                            if (endpoint is null) throw new Exception($"Endpoint with domain <code>{dto.Domain}</code> not found.");

                            // Initialize a new service instance from the endpoint
                            BorgerDkHttpService service = new(endpoint);

                            // Get the municipality from the code
                            BorgerDkMunicipality municipality = BorgerDkMunicipality.GetFromCode(dto.Municipality);

                            // Fetch the article from the web service
                            article = service.GetArticleFromId(dto.ArticleId, municipality);

                            // Update the task status
                            fetchTask.Completed();

                        } catch (Exception ex) {

                            fetchTask.Failed(ex);

                            articleTask.Stop();

                            continue;

                        }

                        try {

                            Import(article);

                            articleTask.SetAction(TaskAction.Updated).Completed();

                            updated++;

                        } catch (Exception ex) {

                            articleTask.Failed(ex);

                        }

                    } else {

                        articleTask
                            .AppendToMessage("No changes found ... skipping article.")
                            .SetAction(TaskAction.NotModified)
                            .Completed();

                        skipped++;

                    }

                } else {

                    articleTask
                        .AppendToMessage("Article no longer exists in web service ... ignoring for now.")
                        .SetAction(TaskAction.Deleted)
                        .Completed();

                    skipped++;

                }

            } catch (Exception ex) {

                articleTask.Failed(ex);

                break;

            }

        }

        // Update the task
        if (task.Status == TaskStatus.Failed) {
            task.Stop();
            return;
        }

        List<string> message = [
            $"updated {updated} {StringUtils.ToPlural("article", updated)}",
            $"skipped {skipped} {StringUtils.ToPlural("article", skipped)}"
        ];

        task
            .AppendToMessage(string.Join(" and ", message).FirstCharToUpper())
            .Completed();

    }

}