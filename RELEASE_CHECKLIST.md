# 公開前チェック

- [x] Assets、Packages、ProjectSettings（Unityの .meta とシーンを含む）を収録。
- [x] Library、Temp、個人の問題集、録画、生成済みビルドを含めない。
- [x] Unity 6000.2.12f1 の作業版で日本語・英単語・長文の練習、作成と保存を確認。
- [x] 自作コードはMIT。第三者素材・問題データは一括で許諾せず、素材の条件は別に扱う。
- [ ] 以前からある Assets/Resources/mondai.json の作成元と収録内容を作者が確認。
- [ ] 最新ソースでWebビルドを作り、英単語・長文・作成・ブラウザー保存・画像／効果音の選択を再確認。
- [ ] GitHub Pagesへ公開後、ログアウト状態で起動・保存・再読み込みを確認し、READMEにプレイ先を掲載。

旧版では、Unityの圧縮ファイルを静的配信し、Chromeで起動と IndexedDB の保存を確認した。ブラウザー保存は Unity の Web テンプレート設定 autoSyncPersistentDataPath を使って同期する。Windows 専用の画像／効果音の選択と現行モードは、公開用Web版で別途確認する。
