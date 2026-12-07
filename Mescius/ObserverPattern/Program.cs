using System.Diagnostics;
using System.Text;
using ObserverDemo;

// Real-time stock ticker: one SUBJECT (StockTicker) pushes price ticks to several OBSERVERS.
// Run: dotnet run   (takes about 3 seconds)

Console.OutputEncoding = Encoding.UTF8;
var output = Console.Out;

var ticker = new StockTicker(onObserverError: (observer, ex) =>
    output.WriteLine($"  !!! {observer.GetType().Name} threw: {ex.Message} (other observers still notified)"));

// --- Observers -------------------------------------------------------------------------------
var board = new PriceBoard(output);
var alert = new PriceAlert("MSFT", threshold: 422.00m, output);
var sma = new MovingAverage(window: 5);
var slowLogger = new SlowAuditLogger(TimeSpan.FromMilliseconds(250));
await using var bufferedLogger = new BufferedObserver<PriceTick>(slowLogger, capacity: 8);

using var boardSub = ticker.Subscribe(board);
var alertSub = ticker.Subscribe(alert);
using var smaSub = ticker.Subscribe(sma);
using var loggerSub = ticker.Subscribe(bufferedLogger); // slow observer wrapped in a queue
var faultySub = ticker.Subscribe(new FaultyObserver());

output.WriteLine($"Market open. Observers subscribed: {ticker.ObserverCount}");

// --- Simulated market feed (the real-time event source) ---------------------------------------
var prices = new Dictionary<string, decimal> { ["MSFT"] = 419.50m, ["AAPL"] = 232.10m, ["NVDA"] = 181.40m };
var random = new Random(42); // fixed seed: same output every run
using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
var clock = Stopwatch.StartNew();
int tick = 0, published = 0;
var publishTime = new Stopwatch(); // total time spent inside Publish

while (await timer.WaitForNextTickAsync())
{
    tick++;
    foreach (var symbol in prices.Keys.ToArray())
    {
        // Random walk: move up to ±0.4% per tick.
        decimal move = prices[symbol] * (decimal)((random.NextDouble() - 0.5) * 0.008);
        prices[symbol] = Math.Round(prices[symbol] + move, 2);

        publishTime.Start();
        ticker.Publish(new PriceTick(symbol, prices[symbol], DateTimeOffset.Now));
        publishTime.Stop();
        published++;
    }

    if (tick == 2)
    {
        faultySub.Dispose(); // remove the faulty plug-in after it has shown its effect
        output.WriteLine($"  --- faulty observer unsubscribed. Observers: {ticker.ObserverCount}");
    }
    if (tick == 15)
    {
        alertSub.Dispose(); // e.g. the user closed the alert window
        output.WriteLine($"  --- alert service unsubscribed. Observers: {ticker.ObserverCount}");
    }
    if (tick == 25) break;
}

ticker.Complete(); // market closed: every remaining observer gets OnCompleted
output.WriteLine($"Feed finished in {clock.ElapsedMilliseconds} ms. Published {published} ticks.");

await bufferedLogger.DisposeAsync(); // let the slow logger drain its queue

// --- Summary ---------------------------------------------------------------------------------
output.WriteLine();
output.WriteLine("Summary");
foreach (var (symbol, price) in board.LatestPrices)
    output.WriteLine($"  {symbol,-5} last {price,8:0.00}   5-tick average {sma.AverageOf(symbol),8:0.00}");
output.WriteLine($"  Alerts raised before unsubscribing: {alert.AlertsRaised}");
output.WriteLine($"  Slow audit logger saved {slowLogger.Saved} ticks, dropped {bufferedLogger.Dropped} (queue full), completed: {slowLogger.Completed}");
output.WriteLine($"  Saved + dropped = {slowLogger.Saved + bufferedLogger.Dropped} of {published} published");
output.WriteLine($"  Average time inside Publish: {publishTime.Elapsed.TotalMilliseconds / published:0.000} ms per tick");
output.WriteLine($"    (calling the 250 ms logger directly would make every Publish take 250 ms or more)");
output.WriteLine($"  Observers left after Complete(): {ticker.ObserverCount}");
