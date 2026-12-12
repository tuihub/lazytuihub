using LazyTuiHub.Examples;

await (
    args.FirstOrDefault() switch
    {
        "api" => GreetingDemo.RunAsync(),
        "workflow" => WorkflowDemo.RunAsync(),
        _ => RssDemo.RunAsync(),
    }
);
