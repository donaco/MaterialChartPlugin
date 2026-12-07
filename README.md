# MaterialChartPlugin

[![Release](https://img.shields.io/github/release/donaco/MaterialChartPlugin.svg?style=flat-square)](https://github.com/donaco/MaterialChartPlugin/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/donaco/MaterialChartPlugin/latest/total.svg?style=flat-square)](https://github.com/donaco/MaterialChartPlugin/releases/latest)

資材のグラフを表示するKanColleViewer用プラグインです。

### 機能
* 資材データの自動記録
* 資材・高速修復材・高速建造材・戦果のグラフ表示
* .csv形式での資材データのエクスポート
* ポップアップウィンドウでのグラフ表示

### 戦果の推定
* 戦果の記録・計算は KanColleViewer 本体が担当し、このプラグインはグラフ表示を担当します。Homeport の戦果表示は小数点以下を切り捨てた整数です。
* 戦闘経験値 ÷ 7,000、EO 戦果、任務報酬の特別戦果を記録します。EO 戦果は `next` の `api_get_eo_rate` と戦闘結果の `api_get_exmap_rate` をそれぞれ加算します。月末の締め切りは日本時間で通常戦果が22時、特別戦果が14時です。
* 引き継ぎ戦果は、記録した当年の提督経験値の増加量 ÷ 50,000 と前月の特別戦果 ÷ 35 の合計です。1月は0です。計算では小数点以下を保持します。
* 導入前の戦果や経験値は復元できません。戦闘以外の経験値は母港で取得した提督経験値の差から推定するため、母港の更新間に月末や年末をまたいだ場合は計上先がずれることがあります。実際の順位表示と一致するとは限りません。
* 「戦果修正」では現在の推定戦果の合計を 0～9999 の整数に設定できます。その時点から小数部分はリセットされ、以後の戦果は通常どおり加算されます。修正は現在の作戦月のみで、翌月への引き継ぎ戦果は変わりません。
* 戦果履歴は提督ごとの `%LOCALAPPDATA%\grabacr.net\KanColleViewer\senka-<提督ID>.json` に保存されます。資材データのインポート・エクスポートには含まれません。

### インストール
* KanColleViewer 5.0.0 以降が必要です。
* 圧縮ファイルを展開し、PluginsフォルダとDLLファイルをKanColleViewer にコピーしてください。

### 削除方法
* KanColleViewer を終了し、PluginsフォルダとDLLファイルを削除してください。
* 設定と資源履歴の保存先は `%LOCALAPPDATA%\grabacr.net\KanColleViewer\Plugins\MaterialChartPlugin\` です。必要に応じて削除してください。
* 旧 `%APPDATA%\terry_u16\MaterialChartPlugin\Settings.xaml` と旧 `%LOCALAPPDATA%\terry_u16\MaterialChartPlugin\` の設定・履歴は自動で引き継ぎます。
* 旧データを削除したい場合は、設定>ブラウザ操作>旧Verのデータを削除する で削除できます。移行結果を確認してから必要に応じて削除してください。
* 新保存先のファイルを削除した場合、旧ファイルが残っていると再取り込みされます。

### ライセンス
* [The MIT License (MIT)](LICENSE.txt)

### ダウンロード
[![Release](https://img.shields.io/github/release/donaco/MaterialChartPlugin.svg?style=flat-square)](https://github.com/donaco/MaterialChartPlugin/releases/latest) [MaterialChartPlugin - GitHub Releases Page](https://github.com/donaco/MaterialChartPlugin/releases/latest)


### 使用ライブラリ
以下のライブラリおよびプロジェクトを参照しています。

#### [KanColleViewer](https://github.com/Grabacr07/KanColleViewer)
> The MIT License (MIT)
> 
> Copyright (c) 2013 Grabacr07
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [licenses/KanColleViewer.txt](licenses/KanColleViewer.txt)

#### [CommunityToolkit.Mvvm](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2)
* **用途 :** ViewModel の変更通知 (`ObservableObject`)
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [https://licenses.nuget.org/MIT](https://licenses.nuget.org/MIT)

#### [Microsoft.Xaml.Behaviors.Wpf](https://www.nuget.org/packages/Microsoft.Xaml.Behaviors.Wpf/1.1.142)
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [https://licenses.nuget.org/MIT](https://licenses.nuget.org/MIT)

#### [System.ComponentModel.Composition](https://www.nuget.org/packages/System.ComponentModel.Composition/9.0.0)
* **用途 :** MEF によるプラグイン公開
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [https://licenses.nuget.org/MIT](https://licenses.nuget.org/MIT)

#### [System.Reactive](https://www.nuget.org/packages/System.Reactive/6.1.0)
* **用途 :** 非同期処理
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [licenses/SystemReactive.txt](licenses/SystemReactive.txt)

#### [Silverlight/WPF Data Visualization](http://dlaa.me/blog/post/9999344)
* **用途 :** `System.Windows.Controls.DataVisualization.Toolkit.dll` によるグラフ表示
> Copyright (c) 2010 David Anson
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [licenses/SilverlightWPFDataVisualization.txt](licenses/SilverlightWPFDataVisualization.txt)