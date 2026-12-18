/**
 * @ts-check
 *
 * GeneralZip documentation sidebar（独立 docs 实例，独立版本线）。
 * 快照命令：npm run docusaurus docs:version:generalzip <版本号>
 *
 * 结构与 GeneralUpdate（sidebars.js）保持一致：
 *   1. Quick Start          — 快速入门
 *   2. Components           — 组件参考文档
 *   3. Release Log          — 发布日志
 */

/** @type {import('@docusaurus/plugin-content-docs').SidebarsConfig} */
const sidebars = {
  zipSidebar: [
    // ── 1. Quick Start ──────────────────────────────────────────────
    {
      type: 'category',
      label: 'Quick Start',
      collapsed: false,
      items: ['quickstart/GeneralZip cookbook'],
    },

    // ── 2. Components ───────────────────────────────────────────────
    {
      type: 'category',
      label: 'Components',
      collapsed: false,
      items: ['doc/GeneralZip'],
    },

    // ── 3. Release Log ──────────────────────────────────────────────
    {
      type: 'category',
      label: 'Release Log',
      collapsed: true,
      items: ['releaselog/GeneralZipReleaselog'],
    },
  ],
};

export default sidebars;
