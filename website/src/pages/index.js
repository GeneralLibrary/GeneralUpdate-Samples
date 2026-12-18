import clsx from "clsx";
import Link from "@docusaurus/Link";
import useDocusaurusContext from "@docusaurus/useDocusaurusContext";
import Layout from "@theme/Layout";
import Heading from "@theme/Heading";
import styles from "./index.module.css";

// 冻结版本号：`docs:version` 冻结新版后，这里 import 的 JSON 会自动更新，
// 首页徽标无需手动维护（webpack 原生支持 JSON 导入）。
import updateVersions from "../../versions.json";
import zipVersions from "../../generalzip_versions.json";
import mauiVersions from "../../gumaui_versions.json";
import avaloniaVersions from "../../guavalonia_versions.json";

const GITHUB_URL = "https://github.com/GeneralLibrary";
const QUICKSTART_URL = "/docs/quickstart/Beginner cookbook";

/* ────────────────────────────────────────────────
   线稿图标：stroke: currentColor，尺寸由 CSS 控制
   ──────────────────────────────────────────────── */
const iconProps = {
  viewBox: "0 0 24 24",
  fill: "none",
  stroke: "currentColor",
  strokeWidth: 1.5,
  strokeLinecap: "round",
  strokeLinejoin: "round",
  "aria-hidden": true,
};

function RocketIcon() {
  return (
    <svg {...iconProps}>
      <path d="M4.5 16.5c-1.5 1.26-2 5-2 5s3.74-.5 5-2c.71-.84.7-2.13-.09-2.91a2.18 2.18 0 0 0-2.91-.09z" />
      <path d="m12 15-3-3a22 22 0 0 1 2-3.95A12.88 12.88 0 0 1 22 2c0 2.72-.78 7.5-6 11a22.35 22.35 0 0 1-4 2z" />
      <path d="M9 12H4s.55-3.03 2-4c1.62-1.08 5 0 5 0" />
      <path d="M12 15v5s3.03-.55 4-2c1.08-1.62 0-5 0-5" />
    </svg>
  );
}

function ArchiveIcon() {
  return (
    <svg {...iconProps}>
      <rect width="20" height="5" x="2" y="3" rx="1" />
      <path d="M4 8v11a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8" />
      <path d="M10 12h4" />
    </svg>
  );
}

function ShieldCheckIcon() {
  return (
    <svg {...iconProps}>
      <path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z" />
      <path d="m9 12 2 2 4-4" />
    </svg>
  );
}

function WrenchIcon() {
  return (
    <svg {...iconProps}>
      <path d="M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z" />
    </svg>
  );
}

function SmartphoneIcon() {
  return (
    <svg {...iconProps}>
      <rect width="14" height="20" x="5" y="2" rx="2" ry="2" />
      <path d="M12 18h.01" />
    </svg>
  );
}

function SparklesIcon() {
  return (
    <svg {...iconProps}>
      <path d="M9.937 15.5A2 2 0 0 0 8.5 14.063l-6.135-1.582a.5.5 0 0 1 0-.962L8.5 9.936A2 2 0 0 0 9.937 8.5l1.582-6.135a.5.5 0 0 1 .963 0L14.063 8.5A2 2 0 0 0 15.5 9.937l6.135 1.581a.5.5 0 0 1 0 .964L15.5 14.063a2 2 0 0 0-1.437 1.437l-1.582 6.135a.5.5 0 0 1-.963 0z" />
      <path d="M20 3v4" />
      <path d="M22 5h-4" />
    </svg>
  );
}

function OrbitIcon() {
  return (
    <svg {...iconProps}>
      <circle cx="12" cy="12" r="3" />
      <circle cx="19" cy="5" r="2" />
      <circle cx="5" cy="19" r="2" />
      <path d="M10.4 21.9a10 10 0 0 0 9.941-15.416" />
      <path d="M13.5 2.1a10 10 0 0 0-9.941 15.416" />
    </svg>
  );
}

/* ────────────────────────────────────────────────
   产品矩阵数据：文案 {zh, en} 二元组；badge 为字符串
   （semver 自动加 v 前缀）或 {zh, en} 标签
   ──────────────────────────────────────────────── */
const PLATFORMS = [
  { name: ".NET", color: "#512bd4" },
  { name: "WPF", color: "#0078d4" },
  { name: "Avalonia", color: "#8b5cf6" },
  { name: "MAUI", color: "#3498db" },
  { name: "Console", color: "#2ecc71" },
];

const PRODUCTS = [
  {
    name: "GeneralUpdate",
    Icon: RocketIcon,
    // 注意：链接必须指向真实文档路由（routeBasePath 本身不是路由，构建会报死链）
    href: "/docs/doc/Component Introduction",
    badge: updateVersions[0],
    flagship: true,
    installCmd: "dotnet add package",
    pkg: "GeneralUpdate",
    description: {
      zh: "轻量级跨平台自动更新组件。Client、Upgrade、Server 与 Tools 拆分设计，通过 manifest + IPC 加密契约串联成全自动更新闭环。",
      en: "Lightweight cross-platform auto-update component. Client, Upgrade, Server and Tools are decoupled and wired into a fully automated update loop via manifest + encrypted IPC contracts.",
    },
    bullets: [
      {
        zh: "Client · Upgrade · Server · Tools 全自动更新闭环",
        en: "Fully automated update loop: Client · Upgrade · Server · Tools",
      },
      {
        zh: "一套 API 适配 WPF / Avalonia / MAUI / Console 等多平台",
        en: "One API across WPF, Avalonia, MAUI, Console and more",
      },
      {
        zh: "基于 .NET Standard 2.0，Apache 2.0 开源协议",
        en: "Built on .NET Standard 2.0, Apache 2.0 licensed",
      },
    ],
  },
  {
    name: "GeneralZip",
    Icon: ArchiveIcon,
    href: "/zip/doc/GeneralZip",
    badge: zipVersions[0],
    description: {
      zh: "跨格式 .NET 压缩组件，覆盖 ZIP、7z、RAR、TAR 等 10+ 归档/压缩格式，支持 WinZip AES 与国密 SM2/SM4 加密。",
      en: "Cross-format .NET compression covering ZIP, 7z, RAR, TAR and 10+ archive formats, with WinZip AES and SM2/SM4 encryption.",
    },
  },
  {
    name: "Bowl",
    Icon: ShieldCheckIcon,
    href: "/bowl/doc/Bowl",
    badge: "Current",
    description: {
      zh: "启动守护组件：监控升级后主程序启动期的崩溃，自动生成 Dump 快照与诊断报告，并支持一键回滚到旧版本。",
      en: "Launch guardian: watches for startup crashes after an upgrade, captures dump snapshots and diagnostics, and rolls back to the previous version.",
    },
  },
  {
    name: "GeneralUpdate.Tools",
    Icon: WrenchIcon,
    href: "/tools/quickstart/GeneralUpdate.PacketTool",
    badge: "Current",
    description: {
      zh: "基于 Avalonia 的跨平台桌面工具，用于生成补丁包、扩展包与版本清单，并执行本地更新仿真验证。",
      en: "Cross-platform desktop tool (Avalonia) for generating patch packages, manifests and running local update simulations.",
    },
  },
  {
    name: "GeneralUpdate.Maui",
    Icon: SmartphoneIcon,
    href: "/maui/doc/GeneralUpdate.Maui.Android",
    badge: mauiVersions[0],
    description: {
      zh: "GeneralUpdate 的 .NET MAUI 实现，将自动更新能力带到 Android 等移动平台。",
      en: "GeneralUpdate for .NET MAUI, bringing auto-update to Android and other mobile platforms.",
    },
  },
  {
    name: "GeneralUpdate.Avalonia",
    Icon: SmartphoneIcon,
    href: "/avalonia/doc/GeneralUpdate.Avalonia.Android",
    badge: avaloniaVersions[0],
    description: {
      zh: "GeneralUpdate 的 Avalonia 实现，覆盖跨平台桌面与移动端场景。",
      en: "GeneralUpdate for Avalonia, covering cross-platform desktop and mobile scenarios.",
    },
  },
  {
    name: "Agent Skills",
    Icon: SparklesIcon,
    href: "/agent-skills/overview",
    badge: "Claude Code",
    description: {
      zh: "Claude Code 技能套件：5 分钟内将 GeneralUpdate 集成到任意 .NET 应用，覆盖 50+ 真实 Issue 沉淀的已知问题。",
      en: "Claude Code skill suite: integrate GeneralUpdate into any .NET app in 5 minutes, covering 50+ known issues from real-world reports.",
    },
  },
  {
    name: "GeneralSpacestation",
    Icon: OrbitIcon,
    href: "/spacestation/GeneralSpacestation",
    badge: { zh: "付费", en: "Commercial" },
    description: {
      zh: "官方商业更新服务（空间站），提供订阅版、个人版与企业版年度授权，含部署指导与技术支持。",
      en: "The official commercial update service (Spacestation), offering subscription, personal and enterprise licenses with deployment guidance and support.",
    },
  },
];

const t = (text, isEn) =>
  typeof text === "string" ? text : isEn ? text.en : text.zh;

const badgeText = (badge, isEn) => {
  if (typeof badge === "string") {
    return /^\d/.test(badge) ? `v${badge}` : badge;
  }
  return isEn ? badge.en : badge.zh;
};

function useIsEn() {
  const { i18n } = useDocusaurusContext();
  return i18n.currentLocale === "en";
}

/* ────────────────────────────────────────────────
   Hero：产品矩阵总览
   ──────────────────────────────────────────────── */
function Hero() {
  const isEn = useIsEn();
  return (
    <div className={styles.heroShell}>
      <header className={styles.hero}>
        <div className={styles.heroInner}>
          <p className={styles.heroNotice}>
            {isEn
              ? "Xinchuang (domestic IT) ready · Industrial-control software outsourcing — "
              : "国产信创适配｜工控软件外包开发，有需求欢迎"}
            <a
              href="https://www.justerzhu.cn/outsourcing"
              target="_blank"
              rel="noopener noreferrer"
            >
              {isEn ? "contact us" : "联系我们"}
            </a>
            {isEn ? "." : "。"}
          </p>
          <span className={styles.eyebrowBadge}>
            GeneralLibrary ·{" "}
            {isEn ? "Open-source .NET Toolkit" : "开源 .NET 工具集"}
          </span>
          <Heading as="h1" className={styles.heroTitle}>
            {isEn ? "Updates limitless, upgrades boundless." : "更新无限，升级无界。"}
          </Heading>
          <p className={styles.heroSubtitle}>
            {isEn
              ? "A lightweight, cross-platform update framework for desktop and mobile — providing KB-level differential patches with low CPU, bandwidth and disk usage."
              : "面向桌面与移动、跨平台的轻量更新框架，提供 KB 级差分补丁，低耗 CPU / 带宽 / 磁盘"}
          </p>
          <div className={styles.heroActions}>
            <Link
              className={clsx(styles.cta, styles.ctaPrimary)}
              to={QUICKSTART_URL}
            >
              {isEn ? "Get Started" : "快速开始"}
              <span className={styles.ctaArrow} aria-hidden="true">
                ›
              </span>
            </Link>
            <a
              className={clsx(styles.cta, styles.ctaGhostLight)}
              href={GITHUB_URL}
              target="_blank"
              rel="noopener noreferrer"
            >
              GitHub
            </a>
          </div>
          <nav
            className={styles.matrixChips}
            aria-label={isEn ? "Product matrix" : "产品矩阵"}
          >
            {PRODUCTS.map((p) => (
              <Link key={p.name} to={p.href} className={styles.matrixChip}>
                <span>{p.name}</span>
                <span className={styles.chipBadge}>
                  {badgeText(p.badge, isEn)}
                </span>
              </Link>
            ))}
          </nav>
          <div
            className={styles.platformRow}
            aria-label={isEn ? "Supported platforms" : "支持平台"}
          >
            {PLATFORMS.map((platform) => (
              <span key={platform.name} className={styles.platformItem}>
                <span
                  className={styles.platformDot}
                  style={{ backgroundColor: platform.color }}
                />
                {platform.name}
              </span>
            ))}
          </div>
        </div>
      </header>
    </div>
  );
}

/* ────────────────────────────────────────────────
   产品矩阵卡片区
   ──────────────────────────────────────────────── */
function FlagshipCard({ product, isEn }) {
  const { name, Icon, href, badge, description, bullets, installCmd, pkg } =
    product;
  return (
    <div className={styles.flagshipCard}>
      <div className={styles.flagshipBody}>
        <div className={styles.flagshipHead}>
          <span className={styles.cardIcon}>
            <Icon />
          </span>
          <Heading as="h3" className={styles.cardName}>
            {name}
          </Heading>
          <span className={styles.versionBadge}>{badgeText(badge, isEn)}</span>
        </div>
        <p className={styles.cardDesc}>{t(description, isEn)}</p>
        <ul className={styles.bulletList}>
          {bullets.map((bullet, idx) => (
            <li key={idx}>{t(bullet, isEn)}</li>
          ))}
        </ul>
        <div className={styles.flagshipActions}>
          <Link
            className={clsx(styles.cta, styles.ctaPrimary, styles.ctaSmall)}
            to={href}
          >
            {isEn ? "View Docs" : "查看文档"}
            <span className={styles.ctaArrow} aria-hidden="true">
              ›
            </span>
          </Link>
          <Link
            className={clsx(styles.cta, styles.ctaGhostLight, styles.ctaSmall)}
            to={QUICKSTART_URL}
          >
            {isEn ? "Get Started" : "快速开始"}
          </Link>
        </div>
      </div>
      <div className={styles.flagshipAside}>
        <div className={styles.terminal}>
          <div className={styles.terminalBar}>
            <span className={clsx(styles.terminalDot, styles.terminalDotR)} />
            <span className={clsx(styles.terminalDot, styles.terminalDotY)} />
            <span className={clsx(styles.terminalDot, styles.terminalDotG)} />
            <span className={styles.terminalTitle}>NuGet</span>
          </div>
          <pre className={styles.terminalBody}>
            <code>
              <span className={styles.terminalPrompt}>$ </span>
              <span className={styles.terminalCmd}>
                dotnet add package
              </span>{" "}
              <span className={styles.terminalPkg}>{pkg}</span>
            </code>
          </pre>
        </div>
      </div>
    </div>
  );
}

function ProductCard({ product, isEn }) {
  const { name, Icon, href, badge, description } = product;
  return (
    <Link to={href} className={styles.productCard}>
      <span className={styles.cardIcon}>
        <Icon />
      </span>
      <div className={styles.cardHead}>
        <Heading as="h3" className={styles.cardName}>
          {name}
        </Heading>
        <span className={styles.versionBadge}>{badgeText(badge, isEn)}</span>
      </div>
      <p className={styles.cardDesc}>{t(description, isEn)}</p>
      <span className={styles.cardMore}>
        {isEn ? "View Docs" : "查看文档"}
        <span className={styles.cardMoreArrow} aria-hidden="true">
          →
        </span>
      </span>
    </Link>
  );
}

function Products() {
  const isEn = useIsEn();
  const flagship = PRODUCTS.find((p) => p.flagship);
  const rest = PRODUCTS.filter((p) => !p.flagship);
  return (
    <section className={styles.products}>
      <div className="container">
        <div className={styles.sectionHeader}>
          <span className={styles.eyebrow}>Products</span>
          <Heading as="h2" className={styles.sectionTitle}>
            {isEn ? "Product Matrix" : "产品矩阵"}
          </Heading>
          <p className={styles.sectionSubtitle}>
            {isEn
              ? "Each component works standalone, or composes into a complete solution."
              : "每个组件独立可用，也可组合成完整的解决方案。"}
          </p>
        </div>
        <FlagshipCard product={flagship} isEn={isEn} />
        <div className={styles.cardGrid}>
          {rest.map((p) => (
            <ProductCard key={p.name} product={p} isEn={isEn} />
          ))}
        </div>
      </div>
    </section>
  );
}

/* ────────────────────────────────────────────────
   底部 CTA
   ──────────────────────────────────────────────── */
function FooterCta() {
  const isEn = useIsEn();
  return (
    <section className={styles.footerCta}>
      <div className={styles.footerCtaInner}>
        <Heading as="h2" className={styles.sectionTitle}>
          {isEn ? "Ready to integrate?" : "准备好集成了吗？"}
        </Heading>
        <p className={styles.sectionSubtitle}>
          {isEn
            ? "Get auto-update running in your .NET app within minutes."
            : "几分钟内，让你的 .NET 应用拥有自动更新能力。"}
        </p>
        <Link
          className={clsx(styles.cta, styles.ctaPrimary)}
          to={QUICKSTART_URL}
        >
          {isEn ? "Get Started in 5 Minutes" : "5 分钟快速开始"}
          <span className={styles.ctaArrow} aria-hidden="true">
            ›
          </span>
        </Link>
      </div>
    </section>
  );
}

export default function Home() {
  const { siteConfig } = useDocusaurusContext();
  const isEn = useIsEn();
  return (
    <Layout
      title={
        isEn
          ? `${siteConfig.title} - Open-source .NET Toolkit Matrix`
          : `${siteConfig.title} - 开源 .NET 工具矩阵`
      }
      description={
        isEn
          ? "GeneralLibrary - 8 open-source components covering auto-update, compression, launch guarding and release tooling for .NET."
          : "GeneralLibrary - 8 个开源组件，覆盖 .NET 应用的自动更新、压缩、启动守护与发布工具链。"
      }
    >
      <div className={styles.pageWrap}>
        <Hero />
        <Products />
        <FooterCta />
      </div>
    </Layout>
  );
}
