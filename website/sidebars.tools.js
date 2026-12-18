/**
 * @ts-check
 *
 * GeneralUpdate.Tools documentation sidebar（独立 docs 实例，尚未冻结文档版本）。
 *
 * 结构与 GeneralUpdate（sidebars.js）保持一致：
 *   1. Quick Start          — Tools 使用指南
 *   2. Components           — （Tools 无组件参考文档，不建此分组）
 *   3. Release Log          — 发布日志
 */

/** @type {import('@docusaurus/plugin-content-docs').SidebarsConfig} */
const sidebars = {
  toolsSidebar: [
    // ── 1. Quick Start ──────────────────────────────────────────────
    {
      type: 'category',
      label: 'Quick Start',
      collapsed: false,
      items: ['quickstart/GeneralUpdate.PacketTool'],
    },

    // ── 3. Release Log ──────────────────────────────────────────────
    {
      type: 'category',
      label: 'Release Log',
      collapsed: true,
      items: ['releaselog/GeneralUpdateToolsReleaselog'],
    },
  ],
};

export default sidebars;
