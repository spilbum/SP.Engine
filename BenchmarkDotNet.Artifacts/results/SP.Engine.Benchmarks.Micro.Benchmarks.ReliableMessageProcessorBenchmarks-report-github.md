```

BenchmarkDotNet v0.14.0, macOS 27.0.1 (26A434) [Darwin 27.0.0]
Apple M4 Pro, 1 CPU, 14 logical and 14 physical cores
.NET SDK 9.0.306
  [Host]     : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD
  DefaultJob : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD


```
| Method                                               | InFlightLimit | Mean      | Error    | StdDev   | Allocated |
|----------------------------------------------------- |-------------- |----------:|---------:|---------:|----------:|
| **&#39;RegisterInFlight + AcknowledgeInFlight&#39;**             | **256**           |  **56.37 ns** | **0.250 ns** | **0.234 ns** |         **-** |
| &#39;ReceiveIngestMessage (In-Order Fast Path)&#39;          | 256           |  25.18 ns | 0.181 ns | 0.169 ns |         - |
| &#39;ReceiveIngestMessage (4-Packet Out-of-Order Burst)&#39; | 256           | 149.70 ns | 1.344 ns | 1.257 ns |         - |
| &#39;PrepareRetransmissions (Half-Full Window Scan)&#39;     | 256           |  21.71 ns | 0.038 ns | 0.034 ns |         - |
| **&#39;RegisterInFlight + AcknowledgeInFlight&#39;**             | **1024**          |  **57.67 ns** | **0.497 ns** | **0.465 ns** |         **-** |
| &#39;ReceiveIngestMessage (In-Order Fast Path)&#39;          | 1024          |  25.09 ns | 0.234 ns | 0.219 ns |         - |
| &#39;ReceiveIngestMessage (4-Packet Out-of-Order Burst)&#39; | 1024          | 156.32 ns | 0.981 ns | 0.870 ns |         - |
| &#39;PrepareRetransmissions (Half-Full Window Scan)&#39;     | 1024          |  22.04 ns | 0.047 ns | 0.044 ns |         - |
| **&#39;RegisterInFlight + AcknowledgeInFlight&#39;**             | **2048**          |  **57.38 ns** | **0.110 ns** | **0.092 ns** |         **-** |
| &#39;ReceiveIngestMessage (In-Order Fast Path)&#39;          | 2048          |  25.27 ns | 0.144 ns | 0.135 ns |         - |
| &#39;ReceiveIngestMessage (4-Packet Out-of-Order Burst)&#39; | 2048          | 152.35 ns | 1.492 ns | 1.246 ns |         - |
| &#39;PrepareRetransmissions (Half-Full Window Scan)&#39;     | 2048          |  22.10 ns | 0.038 ns | 0.035 ns |         - |
