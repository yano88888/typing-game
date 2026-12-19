# 公開チェック

- [x] GitHubに `Assets`、`Packages`、`ProjectSettings` とライセンスを収録。
- [x] Unityのキャッシュ、個人の問題集、録画は含めない。WebGLビルドは `docs/` に分離。
- [x] Unity 6000.2.12f1の作業版で日本語・英単語・長文の練習、作成と保存を確認。
- [x] 日本語の初期問題（`Assets/Resources/mondai.json`）は作者が入力したもの。長文は本作向けの書き下ろし。
- [x] 自作コードにMITライセンスを適用。第三者素材は [素材と出典](THIRD_PARTY_NOTICES.md) を参照。
- [x] Unityで日本語・英単語・長文・作成した問題のランダム出題と一巡後の再シャッフル、時間・ライフでの終了を確認。
- [x] 現行WebGLビルドを作成し、ローカルのChromeで1問だけの試遊が繰り返され、時間切れ後に作成画面へ戻れることを確認。
- [x] GitHub Pagesのデプロイ成功を確認。[プレイページ](https://yano88888.github.io/typing-game/)
- [ ] 公開URLで、ログアウト状態での起動・問題集の保存・再読み込み後の復元まで確認。

Web版の問題集保存はIndexedDBを使用します。背景画像・効果音ファイルの選択はWindowsのUnityエディター版のみ対応です。
