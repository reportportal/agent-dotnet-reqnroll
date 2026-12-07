using ReportPortal.Client.Abstractions.Models;
using ReportPortal.Client.Abstractions.Requests;
using ReportPortal.Shared.Internal.Logging;
using ReportPortal.Shared.MimeTypes;
using Reqnroll.Events;
using Reqnroll.Infrastructure;
using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace ReportPortal.ReqnrollPlugin.LogHandler
{
    /// <summary>
    /// Sends the messages and attachments added with IReqnrollOutputHelper to the log of the current test item.
    /// </summary>
    internal static class OutputForwarder
    {
        private static readonly ITraceLogger _traceLogger = TraceLogManager.Instance.GetLogger(typeof(OutputForwarder));

        // A test thread has its own event publisher and context manager.
        private static readonly ConditionalWeakTable<ITestThreadExecutionEventPublisher, object> _subscribed =
            new ConditionalWeakTable<ITestThreadExecutionEventPublisher, object>();

        public static void Subscribe(ITestThreadExecutionEventPublisher events, IContextManager contextManager)
        {
            _subscribed.GetValue(events, publisher =>
            {
                publisher.AddHandler<OutputAddedEvent>(e =>
                {
                    if (!string.IsNullOrWhiteSpace(e.Text))
                    {
                        Log(contextManager, () => CreateRequest(e.Text));
                    }
                });

                publisher.AddHandler<AttachmentAddedEvent>(e => Log(contextManager, () =>
                {
                    var name = Path.GetFileName(e.FilePath);
                    var request = CreateRequest(name);
                    request.Attach = new LogItemAttach
                    {
                        Name = name,
                        MimeType = MimeTypeMap.GetMimeType(Path.GetExtension(name)),
                        Data = File.ReadAllBytes(e.FilePath)
                    };

                    return request;
                }));

                return publisher;
            });
        }

        private static CreateLogItemRequest CreateRequest(string text)
        {
            return new CreateLogItemRequest
            {
                Level = LogLevel.Info,
                Time = DateTime.UtcNow,
                Text = text
            };
        }

        private static void Log(IContextManager contextManager, Func<CreateLogItemRequest> createRequest)
        {
            try
            {
                var reporter = ReportPortalAddin.GetStepTestReporter(contextManager.StepContext)
                    ?? ReportPortalAddin.GetScenarioTestReporter(contextManager.ScenarioContext)
                    ?? ReportPortalAddin.GetFeatureTestReporter(contextManager.FeatureContext);

                reporter?.Log(createRequest());
            }
            catch (Exception exp)
            {
                _traceLogger.Error(exp.ToString());
            }
        }
    }
}
