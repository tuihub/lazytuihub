using LazyTuiHub.Examples;

await (
    args.FirstOrDefault() switch
    {
        "api" => ApiDemo.RunAsync(),
        "workflow" => WorkflowDemo.RunAsync(),
        _ => RssDemo.RunAsync(),
    }
);
