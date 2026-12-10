```

BenchmarkDotNet v0.14.0, macOS 27.0.1 (26A434) [Darwin 27.0.0]
Apple M4 Pro, 1 CPU, 14 logical and 14 physical cores
.NET SDK 9.0.306
  [Host]     : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD
  DefaultJob : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD


```
| Method                                          | BufferSize | Mean           | Error         | StdDev         | Median         | Ratio     | RatioSD  | Gen0   | Completed Work Items | Lock Contentions | Allocated | Alloc Ratio |
|------------------------------------------------ |----------- |---------------:|--------------:|---------------:|---------------:|----------:|---------:|-------:|---------------------:|-----------------:|----------:|------------:|
| **&#39;BufferOwnerPool Rent+Dispose&#39;**                  | **128**        |      **15.409 ns** |     **0.0603 ns** |      **0.0535 ns** |      **15.415 ns** |      **3.71** |     **0.02** |      **-** |                    **-** |                **-** |         **-** |        **0.00** |
| &#39;new byte[] Allocation&#39;                         | 128        |       4.149 ns |     0.0230 ns |      0.0215 ns |       4.145 ns |      1.00 |     0.01 | 0.0182 |                    - |                - |     152 B |        1.00 |
| &#39;ProtocolScope&lt;T&gt; Rent+Dispose&#39;                 | 128        |       4.787 ns |     0.0550 ns |      0.0515 ns |       4.781 ns |      1.15 |     0.01 |      - |                    - |                - |         - |        0.00 |
| &#39;MessagePool&lt;TcpMessage&gt; Rent+Return&#39;           | 128        |       7.233 ns |     0.0116 ns |      0.0097 ns |       7.231 ns |      1.74 |     0.01 |      - |                    - |                - |         - |        0.00 |
| &#39;ByteRingBuffer Write+Read+Advance&#39;             | 128        |      15.662 ns |     0.0341 ns |      0.0285 ns |      15.651 ns |      3.78 |     0.02 |      - |                    - |                - |         - |        0.00 |
| &#39;BufferOwnerPool MultiThread (4 Threads x 256)&#39; | 128        | 196,779.618 ns | 3,917.0203 ns | 11,048.0260 ns | 200,476.700 ns | 47,431.81 | 2,660.06 | 0.2441 |               5.0066 |                - |    2615 B |       17.20 |
|                                                 |            |                |               |                |                |           |          |        |                      |                  |           |             |
| **&#39;BufferOwnerPool Rent+Dispose&#39;**                  | **1024**       |      **15.401 ns** |     **0.0695 ns** |      **0.0650 ns** |      **15.395 ns** |      **0.63** |     **0.01** |      **-** |                    **-** |                **-** |         **-** |        **0.00** |
| &#39;new byte[] Allocation&#39;                         | 1024       |      24.433 ns |     0.2570 ns |      0.2404 ns |      24.466 ns |      1.00 |     0.01 | 0.1253 |                    - |                - |    1048 B |        1.00 |
| &#39;ProtocolScope&lt;T&gt; Rent+Dispose&#39;                 | 1024       |       4.747 ns |     0.0529 ns |      0.0495 ns |       4.747 ns |      0.19 |     0.00 |      - |                    - |                - |         - |        0.00 |
| &#39;MessagePool&lt;TcpMessage&gt; Rent+Return&#39;           | 1024       |       6.479 ns |     0.0103 ns |      0.0086 ns |       6.479 ns |      0.27 |     0.00 |      - |                    - |                - |         - |        0.00 |
| &#39;ByteRingBuffer Write+Read+Advance&#39;             | 1024       |      32.952 ns |     0.0867 ns |      0.0768 ns |      32.942 ns |      1.35 |     0.01 |      - |                    - |                - |         - |        0.00 |
| &#39;BufferOwnerPool MultiThread (4 Threads x 256)&#39; | 1024       | 206,866.486 ns | 3,924.8687 ns |  3,671.3246 ns | 207,635.854 ns |  8,467.43 |   166.59 | 0.2441 |               5.0066 |                - |    2621 B |        2.50 |
|                                                 |            |                |               |                |                |           |          |        |                      |                  |           |             |
| **&#39;BufferOwnerPool Rent+Dispose&#39;**                  | **4096**       |      **15.910 ns** |     **0.0319 ns** |      **0.0266 ns** |      **15.908 ns** |      **0.16** |     **0.00** |      **-** |                    **-** |                **-** |         **-** |        **0.00** |
| &#39;new byte[] Allocation&#39;                         | 4096       |      96.951 ns |     1.3001 ns |      1.2161 ns |      96.693 ns |      1.00 |     0.02 | 0.4923 |                    - |                - |    4120 B |        1.00 |
| &#39;ProtocolScope&lt;T&gt; Rent+Dispose&#39;                 | 4096       |       4.936 ns |     0.0417 ns |      0.0370 ns |       4.943 ns |      0.05 |     0.00 |      - |                    - |                - |         - |        0.00 |
| &#39;MessagePool&lt;TcpMessage&gt; Rent+Return&#39;           | 4096       |       6.495 ns |     0.0138 ns |      0.0122 ns |       6.494 ns |      0.07 |     0.00 |      - |                    - |                - |         - |        0.00 |
| &#39;ByteRingBuffer Write+Read+Advance&#39;             | 4096       |      71.974 ns |     1.4697 ns |      1.6925 ns |      72.227 ns |      0.74 |     0.02 |      - |                    - |                - |         - |        0.00 |
| &#39;BufferOwnerPool MultiThread (4 Threads x 256)&#39; | 4096       | 215,092.120 ns | 4,102.5144 ns |  4,883.7520 ns | 214,954.885 ns |  2,218.88 |    56.08 | 0.2441 |               5.0059 |           0.0005 |    2630 B |        0.64 |
