/**
 * @ts-check
 *
 * GeneralUpdate-Samples documentation sidebar（独立 docs 实例，尚未冻结文档版本）。
 *
 * 结构与 GeneralUpdate（sidebars.js）保持一致：
 *   1. Quick Start          — 示例中心说明（运行与使用引导）
 *   2. Components           — （无组件参考文档，不建此分组）
 *   3. Release Log          — （暂无发布日志，不建此分组）
 */

/** @type {import('@docusaurus/plugin-content-docs').SidebarsConfig} */
const sidebars = {
  samplesSidebar: [
    // ── 1. Quick Start ──────────────────────────────────────────────
    {
      type: 'category',
      label: 'Quick Start',
      collapsed: false,
      items: ['GeneralUpdate.Samples', 'GeneralUpdate.Samples.Native'],
    },
  ],
};

export default sidebars;
