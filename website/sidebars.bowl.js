/**
 * @ts-check
 *
 * Bowl documentation sidebar（独立 docs 实例，独立版本线）。
 *
 * 结构与 GeneralUpdate（sidebars.js）保持一致：
 *   1. Quick Start          — 快速入门
 *   2. Components           — 组件参考文档 + 执行流程详解
 *   3. Release Log          — （暂无发布日志，不建此分组）
 */

/** @type {import('@docusaurus/plugin-content-docs').SidebarsConfig} */
const sidebars = {
  bowlSidebar: [
    // ── 1. Quick Start ──────────────────────────────────────────────
    {
      type: 'category',
      label: 'Quick Start',
      collapsed: false,
      items: ['quickstart/Bowl cookbook'],
    },

    // ── 2. Components ───────────────────────────────────────────────
    {
      type: 'category',
      label: 'Components',
      collapsed: false,
      items: [
        'doc/Bowl',
        {
          type: 'category',
          label: '执行流程详解',
          collapsible: true,
          collapsed: true,
          items: ['doc/Bowl-flow'],
        },
      ],
    },
  ],
};

export default sidebars;
