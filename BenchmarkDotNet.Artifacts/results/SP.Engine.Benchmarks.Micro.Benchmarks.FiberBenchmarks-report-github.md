```

BenchmarkDotNet v0.14.0, macOS 27.0.1 (26A434) [Darwin 27.0.0]
Apple M4 Pro, 1 CPU, 14 logical and 14 physical cores
.NET SDK 9.0.306
  [Host]     : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD
  DefaultJob : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD


```
| Method                            | JobCount | Mean       | Error     | StdDev    | Completed Work Items | Lock Contentions | Gen0   | Allocated |
|---------------------------------- |--------- |-----------:|----------:|----------:|---------------------:|-----------------:|-------:|----------:|
| **&#39;BatchQueue Enqueue+DequeueBatch&#39;** | **100**      |   **1.400 μs** | **0.0216 μs** | **0.0202 μs** |                    **-** |                **-** |      **-** |         **-** |
| &#39;ThreadFiber Enqueue+Drain&#39;       | 100      |  10.994 μs | 0.2029 μs | 0.1799 μs |                    - |                - |      - |         - |
| &#39;PoolFiber Enqueue+Drain&#39;         | 100      |  15.111 μs | 0.2913 μs | 0.3354 μs |               6.2457 |                - | 0.0610 |     600 B |
| **&#39;BatchQueue Enqueue+DequeueBatch&#39;** | **1000**     |  **17.324 μs** | **0.2924 μs** | **0.2735 μs** |                    **-** |                **-** |      **-** |         **-** |
| &#39;ThreadFiber Enqueue+Drain&#39;       | 1000     |  40.031 μs | 0.7498 μs | 0.8635 μs |                    - |                - |      - |         - |
| &#39;PoolFiber Enqueue+Drain&#39;         | 1000     | 140.911 μs | 2.5527 μs | 2.2629 μs |              55.1136 |                - | 0.6104 |    5291 B |
