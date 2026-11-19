# uwPDF 官网

基于 Astro 的独立静态官网。视觉依据为项目中确认的 Fluent 叠纸设计稿；原始商店素材与应用截图通过 Astro Image 输出优化格式和响应式尺寸，无需外部图片服务或运行时框架。

## 本地运行

需要 Node.js 22.22+（偶数版本），推荐 Node.js 24 LTS。

```sh
cd website
npm ci
npm run dev
```

## 检查与构建

```sh
npm run check
npm run build
npm run check:seo
npm run preview
```

构建结果位于 `dist/`，可部署到静态主机。默认根路径；如发布到 GitHub Pages 子路径，在构建环境设置 `BASE_PATH=/uwPDF/`。所有本地图片通过 Astro 导入，图标也使用配置后的基础路径。

页面包括响应式首屏、阅读/批注/OCR 功能、支持鼠标与方向键的截图选项卡，以及下载和安装说明。下载始终指向 GitHub 最新发布页，不绑定易失效的具体版本或假设 Microsoft Store 已上架。

## 多语言

简体中文位于 `/`；繁体中文、日语和英语分别位于 `/zh-tw/`、`/ja/`、`/en/`。顶部语言菜单保留当前区段，不根据浏览器语言强制跳转。四种语言均在构建时生成完整 HTML，禁用 JavaScript 也能访问各语言内容。翻译集中维护在 `src/i18n/messages.json`，简中文案作为键；新增文案时应同步提供三种译文，缺失翻译会让构建失败。应用截图保持真实界面，不修改截图内文字。

## 隐私政策

四种语言的政策页面分别位于 `/privacy/`、`/zh-tw/privacy/`、`/ja/privacy/`、`/en/privacy/`，页脚均有入口。内容维护在 `src/i18n/privacy.json`，更新时间为 2026-10-18。政策页切换语言时保持政策路径和区段；页眉功能链接返回相应语言首页。

政策依据当前应用与网站代码说明本地 PDF/OCR/批注、完整 PDF 历史副本、磁贴显示、分享与打印、数据清理和外部服务。实际部署后若加入统计、Cookie、表单或第三方资源，应同步更新四种语言的政策；托管日志条款也应随实际服务配置补充。

## SEO 与正式域名

默认正式地址为 `https://uwpdf.benli06.site/`。四种语言拥有各自的搜索标题、描述、自指 canonical、绝对地址 hreflang（包含 x-default）、Open Graph 与 Twitter 大图卡片。软件结构化数据只描述现有功能，不添加价格、评分或评论。

`/sitemap.xml` 包含四种语言及互相对应的语言链接，`/robots.txt` 声明站点地图。分享图片由现有素材构建为 1200×630 JPEG。

部署时如需覆盖域名，可在构建环境设置 `SITE_URL=https://your-domain.example`，只填写域名源地址，子目录通过 `BASE_PATH` 设置。开发模式自动禁止索引；为公开预览构建时设置 `SEO_NOINDEX=true`，输出 noindex 标签、禁止抓取的 robots.txt 和空站点地图。正式构建不要设置该变量。

发布后向 Google Search Console / Bing Webmaster Tools 提交正式站点地图；域名验证和收录状态需要在对应账号中完成。本地构建验证不代表网站已经部署或被搜索引擎收录。

素材来自 `docs/screenshots/`、`LitePdfViewer/Branding/` 与用户提供的 store assets。修改源素材后应同步本目录 `src/assets/` 中的副本。
