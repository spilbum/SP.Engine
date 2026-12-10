```

BenchmarkDotNet v0.14.0, macOS 27.0.1 (26A434) [Darwin 27.0.0]
Apple M4 Pro, 1 CPU, 14 logical and 14 physical cores
.NET SDK 9.0.306
  [Host]     : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD
  DefaultJob : .NET 8.0.0 (8.0.23.53103), Arm64 RyuJIT AdvSIMD


```
| Method                                                 | Mean      | Error     | StdDev    | Gen0   | Allocated |
|------------------------------------------------------- |----------:|----------:|----------:|-------:|----------:|
| &#39;SourceGen Serialize (Small Fixed)&#39;                    |  4.685 ns | 0.0775 ns | 0.0647 ns |      - |         - |
| &#39;SourceGen Deserialize (Small Fixed)&#39;                  |  5.637 ns | 0.0155 ns | 0.0138 ns |      - |         - |
| &#39;SourceGen Serialize (Variable)&#39;                       | 30.145 ns | 0.0903 ns | 0.0844 ns |      - |         - |
| &#39;SourceGen Deserialize (Variable)&#39;                     | 40.979 ns | 0.0978 ns | 0.0915 ns | 0.0258 |     216 B |
| &#39;NetWriter/NetReader Raw Primitives&#39;                   | 15.665 ns | 0.1757 ns | 0.1558 ns |      - |         - |
| &#39;System.Text.Json Serialize (Small Fixed, Baseline)&#39;   | 60.680 ns | 0.1839 ns | 0.1721 ns | 0.0057 |      48 B |
| &#39;System.Text.Json Deserialize (Small Fixed, Baseline)&#39; | 94.015 ns | 0.7087 ns | 0.6629 ns | 0.0057 |      48 B |
| &#39;System.Text.Json Serialize (Variable, Baseline)&#39;      | 60.786 ns | 1.1916 ns | 1.1146 ns | 0.0057 |      48 B |
| &#39;System.Text.Json Deserialize (Variable, Baseline)&#39;    | 93.858 ns | 0.4452 ns | 0.3947 ns | 0.0057 |      48 B |
