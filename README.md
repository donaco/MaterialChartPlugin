# MaterialChartPlugin

[![Release](https://img.shields.io/github/release/donaco/MaterialChartPlugin.svg?style=flat-square)](https://github.com/donaco/MaterialChartPlugin/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/donaco/MaterialChartPlugin/latest/total.svg?style=flat-square)](https://github.com/donaco/MaterialChartPlugin/releases/latest)

資材のグラフを表示するKanColleViewer用プラグインです。

### 機能
* 資材データの自動記録
* 資材・高速修復材・高速建造材・戦果のグラフ表示
* 戦果表示は戦果や資材の更新時、および日本時間の月末22時に更新します。
* .dat形式での資材履歴と戦果のインポート・エクスポート（旧形式の.datも読み込み可能）
* .csv形式での資材データと戦果のインポート・エクスポート（戦果は現在の表示期間）
* ポップアップウィンドウでのグラフ表示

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

#### [Microsoft.Xaml.Behaviors.Wpf](https://www.nuget.org/packages/Microsoft.Xaml.Behaviors.Wpf/1.1.161)
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [https://licenses.nuget.org/MIT](https://licenses.nuget.org/MIT)

#### [System.ComponentModel.Composition](https://www.nuget.org/packages/System.ComponentModel.Composition/11.0.1)
* **用途 :** MEF によるプラグイン公開
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [https://licenses.nuget.org/MIT](https://licenses.nuget.org/MIT)

#### [System.Reactive](https://www.nuget.org/packages/System.Reactive/7.0.0)
* **用途 :** 非同期処理
* **ライセンス :** The MIT License (MIT)
* **ライセンス全文 :** [licenses/SystemReactive.txt](licenses/SystemReactive.txt)

#### [Silverlight/WPF Data Visualization](https://dlaa.me/blog/post/9999344)
* **用途 :** `System.Windows.Controls.DataVisualization.Toolkit.dll` によるグラフ表示
* **著作権表示 :** © Microsoft Corporation. All rights reserved.
* **ライセンス :** Microsoft Public License (Ms-PL)
* **ライセンス全文 :** [Microsoft Public License](https://licenses.nuget.org/MS-PL)
* **配布元の保存版 :** [Internet Archive](https://web.archive.org/web/20160405054718id_/http://dlaa.me/Samples/SilverlightWpfDataVisualization/SilverlightWpfDataVisualization.zip) の `Binaries/WPF4` に含まれる DLL と一致します。