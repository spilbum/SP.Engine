```

BenchmarkDotNet v0.14.0, macOS 27.0.1 (26A434) [Darwin 27.0.0]
Apple M4 Pro, 1 CPU, 14 logical and 14 physical cores
.NET SDK 9.0.306
  [Host]     : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD
  DefaultJob : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD


```
| Method                                      | PayloadSize | Mean         | Error      | StdDev     | Gen0   | Allocated |
|-------------------------------------------- |------------ |-------------:|-----------:|-----------:|-------:|----------:|
| **&#39;AesGcm Encrypt&#39;**                            | **64**          | **1,307.997 ns** |  **8.4225 ns** |  **7.4663 ns** |      **-** |         **-** |
| &#39;AesGcm Decrypt&#39;                            | 64          | 1,206.418 ns |  5.9486 ns |  5.2733 ns |      - |         - |
| &#39;LZ4 Compress&#39;                              | 64          |   468.053 ns |  9.3725 ns | 16.1670 ns |      - |         - |
| &#39;LZ4 Decompress&#39;                            | 64          |     7.192 ns |  0.0206 ns |  0.0183 ns |      - |         - |
| &#39;FragmentAssembler (4-Fragment Reassembly)&#39; | 64          |   343.415 ns |  0.9867 ns |  0.9230 ns | 0.0048 |      40 B |
| **&#39;AesGcm Encrypt&#39;**                            | **512**         | **1,415.515 ns** |  **4.7479 ns** |  **3.9647 ns** |      **-** |         **-** |
| &#39;AesGcm Decrypt&#39;                            | 512         | 1,324.709 ns |  4.8087 ns |  4.4981 ns |      - |         - |
| &#39;LZ4 Compress&#39;                              | 512         |   509.238 ns | 10.1106 ns | 24.2244 ns |      - |         - |
| &#39;LZ4 Decompress&#39;                            | 512         |    21.924 ns |  0.0522 ns |  0.0488 ns |      - |         - |
| &#39;FragmentAssembler (4-Fragment Reassembly)&#39; | 512         |   369.826 ns |  7.3086 ns |  6.8365 ns | 0.0048 |      40 B |
| **&#39;AesGcm Encrypt&#39;**                            | **1400**        | **1,531.621 ns** |  **7.1686 ns** |  **5.9861 ns** |      **-** |         **-** |
| &#39;AesGcm Decrypt&#39;                            | 1400        | 1,441.262 ns |  5.9873 ns |  5.6005 ns |      - |         - |
| &#39;LZ4 Compress&#39;                              | 1400        |   547.044 ns | 10.8820 ns | 26.4884 ns |      - |         - |
| &#39;LZ4 Decompress&#39;                            | 1400        |    56.721 ns |  0.1310 ns |  0.1161 ns |      - |         - |
| &#39;FragmentAssembler (4-Fragment Reassembly)&#39; | 1400        |   396.177 ns |  6.0218 ns |  5.3381 ns | 0.0048 |      40 B |
| **&#39;AesGcm Encrypt&#39;**                            | **4096**        | **1,872.899 ns** |  **9.7352 ns** |  **8.6300 ns** |      **-** |         **-** |
| &#39;AesGcm Decrypt&#39;                            | 4096        | 1,820.055 ns | 14.5169 ns | 13.5791 ns |      - |         - |
| &#39;LZ4 Compress&#39;                              | 4096        |   659.237 ns | 13.2041 ns | 26.3700 ns |      - |         - |
| &#39;LZ4 Decompress&#39;                            | 4096        |   148.174 ns |  0.2569 ns |  0.2278 ns |      - |         - |
| &#39;FragmentAssembler (4-Fragment Reassembly)&#39; | 4096        |   465.652 ns |  5.1749 ns |  4.8406 ns | 0.0048 |      40 B |
