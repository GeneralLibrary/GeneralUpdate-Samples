/**
 * @ts-check
 *
 * GeneralUpdate.Avalonia documentation sidebar（独立 docs 实例，独立版本线）。
 * 快照命令：npm run docusaurus docs:version:guavalonia <版本号>
 *
 * 结构与 GeneralUpdate（sidebars.js）保持一致：
 *   1. Quick Start          — 实战手册
 *   2. Components           — 组件参考文档 + 执行流程详解
 *   3. Release Log          — 发布日志
 */

/** @type {import('@docusaurus/plugin-content-docs').SidebarsConfig} */
const sidebars = {
  avaloniaSidebar: [
    // ── 1. Quick Start ──────────────────────────────────────────────
    {
      type: 'category',
      label: 'Quick Start',
      collapsed: false,
      items: ['quickstart/Avalonia Android cookbook'],
    },

    // ── 2. Components ───────────────────────────────────────────────
    {
      type: 'category',
      label: 'Components',
      collapsed: false,
      items: [
        'doc/GeneralUpdate.Avalonia.Android',
        {
          type: 'category',
          label: '执行流程详解',
          collapsible: true,
          collapsed: true,
          items: ['doc/Avalonia.Android-flow'],
        },
      ],
    },

    // ── 3. Release Log ──────────────────────────────────────────────
    {
      type: 'category',
      label: 'Release Log',
      collapsed: true,
      items: ['releaselog/GeneralUpdateAvaloniaReleaselog'],
    },
  ],
};

export default sidebars;
