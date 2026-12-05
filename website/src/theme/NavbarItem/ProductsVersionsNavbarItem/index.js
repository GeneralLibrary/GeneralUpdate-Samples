/**
 * 自定义导航栏类型 productsVersions（经 src/theme/NavbarItem/ComponentTypes 注册）
 *
 * "文档"下拉展开为**双栏面板**：左栏是产品列表（一级项），
 * 右栏显示选中产品的文档版本（悬停/点击产品即切换右栏），
 * 不再有平铺的版本号，也没有浮动子菜单。通常隐藏未发布的
 * current（"Next"）；尚无版本快照的产品可通过 showCurrentVersion 显示。
 *
 * 版本列表随各实例的 docs:version 自动更新，发布新版无需改导航配置。
 * 切换版本时优先跳转到当前页面在目标版本下的对应文档（保留 ?search#hash），
 * 做不到时回退到该版本的主文档。移动端为产品折叠子列表。
 */
import React, {useState, useRef, useEffect} from 'react';
import clsx from 'clsx';
import {useCollapsible, Collapsible} from '@docusaurus/theme-common';
import {useLocalPathname} from '@docusaurus/theme-common/internal';
import {useLocation} from '@docusaurus/router';
import {
  useVersions,
  useActiveDocContext,
} from '@docusaurus/plugin-content-docs/client';
import {useDocsPreferredVersion} from '@docusaurus/theme-common';
import NavbarNavLink from '@theme/NavbarItem/NavbarNavLink';

const getVersionMainDoc = (version) =>
  version.docs.find((doc) => doc.id === version.mainDocId);

/** 解析一个产品分组下实际可跳转的版本列表 */
function useGroupVersions(group, hideCurrentVersion) {
  const versions = useVersions(group.docsPluginId);
  const activeDocContext = useActiveDocContext(group.docsPluginId);
  const {savePreferredVersionName} = useDocsPreferredVersion(group.docsPluginId);
  const visibleVersions = hideCurrentVersion && !group.showCurrentVersion
    ? versions.filter((version) => version.name !== 'current')
    : versions;
  const entries = visibleVersions
    .map((version) => ({
      version,
      // 尽量跳转到当前页面在该版本下的对应文档；做不到时回退到版本主文档
      doc:
        activeDocContext.alternateDocVersions[version.name] ??
        getVersionMainDoc(version),
    }))
    .filter((entry) => entry.doc);
  return {entries, savePreferredVersionName};
}

/** 左栏：产品行（悬停/点击选中，右栏随之显示该产品的版本） */
function ProductRow({group, active, hideCurrentVersion, onSelect}) {
  const {entries} = useGroupVersions(group, hideCurrentVersion);
  if (entries.length === 0) {
    return null;
  }
  return (
    <li>
      <button
        type="button"
        className={clsx('pvm-product', {'pvm-product--active': active})}
        onMouseEnter={() => onSelect(group.docsPluginId)}
        onFocus={() => onSelect(group.docsPluginId)}
        onClick={() => onSelect(group.docsPluginId)}>
        {group.label}
      </button>
    </li>
  );
}

/** 右栏：选中产品的版本列表 */
function VersionsColumn({group, hideCurrentVersion, search, hash, onClose}) {
  const {entries, savePreferredVersionName} =
    useGroupVersions(group, hideCurrentVersion);
  return (
    <>
      <li className="pvm-versions-header">{group.label}</li>
      {entries.map(({version, doc}) => (
        <li key={version.name}>
          <NavbarNavLink
            isDropdownItem
            activeClassName="pvm-version--active"
            className="dropdown__link pvm-version"
            label={version.label}
            to={`${doc.path}${search}${hash}`}
            onClick={() => {
              savePreferredVersionName(version.name);
              onClose?.();
            }}
          />
        </li>
      ))}
    </>
  );
}

/** 桌面端：悬停/点开展开的双栏面板（结构对齐官方 DropdownNavbarItem） */
function DesktopLayout({label, position, className, groups, hideCurrentVersion, ...props}) {
  const {pathname, search, hash} = useLocation();
  const dropdownRef = useRef(null);
  const [showDropdown, setShowDropdown] = useState(false);
  // 默认选中与当前页面匹配的产品，否则第一个产品
  const [activeId, setActiveId] = useState(() => {
    const match = groups.find(
      (group) => group.basePath && pathname.startsWith(group.basePath),
    );
    return (match ?? groups[0])?.docsPluginId;
  });
  useEffect(() => {
    const handleClickOutside = (event) => {
      if (!dropdownRef.current || dropdownRef.current.contains(event.target)) {
        return;
      }
      setShowDropdown(false);
    };
    document.addEventListener('mousedown', handleClickOutside);
    document.addEventListener('touchstart', handleClickOutside);
    document.addEventListener('focusin', handleClickOutside);
    return () => {
      document.removeEventListener('mousedown', handleClickOutside);
      document.removeEventListener('touchstart', handleClickOutside);
      document.removeEventListener('focusin', handleClickOutside);
    };
  }, [dropdownRef]);
  const activeGroup =
    groups.find((group) => group.docsPluginId === activeId) ?? groups[0];
  return (
    <div
      ref={dropdownRef}
      className={clsx('navbar__item', 'dropdown', 'dropdown--hoverable', {
        'dropdown--right': position === 'right',
        'dropdown--show': showDropdown,
      })}>
      <NavbarNavLink
        aria-haspopup="true"
        aria-expanded={showDropdown}
        role="button"
        href={props.to ? undefined : '#'}
        className={clsx('navbar__link', className)}
        {...props}
        label={label}
        onClick={props.to ? undefined : (e) => e.preventDefault()}
        onKeyDown={(e) => {
          if (e.key === 'Enter') {
            e.preventDefault();
            setShowDropdown(!showDropdown);
          }
        }}
      />
      <ul className="dropdown__menu products-versions-panel">
        <li className="pvm-products">
          <ul className="pvm-products-list">
            {groups.map((group) => (
              <ProductRow
                key={group.docsPluginId}
                group={group}
                active={group.docsPluginId === activeGroup.docsPluginId}
                hideCurrentVersion={hideCurrentVersion}
                onSelect={setActiveId}
              />
            ))}
          </ul>
        </li>
        <li className="pvm-versions">
          <ul className="pvm-versions-list">
            <VersionsColumn
              key={activeGroup.docsPluginId}
              group={activeGroup}
              hideCurrentVersion={hideCurrentVersion}
              search={search}
              hash={hash}
              onClose={() => setShowDropdown(false)}
            />
          </ul>
        </li>
      </ul>
    </div>
  );
}

/** 移动端：抽屉里的可折叠子菜单（结构对齐官方 DropdownNavbarItemMobile） */
function MobileLayout({label, className, groups, hideCurrentVersion, ...props}) {
  const {search, hash} = useLocation();
  const localPathname = useLocalPathname();
  // 当前页面属于某个产品的文档时，自动展开该下拉
  const containsActive = groups.some(
    (group) => group.basePath && localPathname.startsWith(group.basePath),
  );
  const {collapsed, toggleCollapsed, setCollapsed} = useCollapsible({
    initialState: () => !containsActive,
  });
  useEffect(() => {
    if (containsActive) {
      setCollapsed(!containsActive);
    }
  }, [localPathname, containsActive, setCollapsed]);
  return (
    <li
      className={clsx('menu__list-item', {
        'menu__list-item--collapsed': collapsed,
      })}>
      <NavbarNavLink
        role="button"
        className={clsx(
          'menu__link menu__link--sublist menu__link--sublist-caret',
          className,
        )}
        {...props}
        label={label}
        onClick={(e) => {
          e.preventDefault();
          toggleCollapsed();
        }}
      />
      <Collapsible lazy as="ul" className="menu__list" collapsed={collapsed}>
        {groups.map((group) => (
          <GroupSectionMobile
            key={group.docsPluginId}
            group={group}
            hideCurrentVersion={hideCurrentVersion}
            search={search}
            hash={hash}
          />
        ))}
      </Collapsible>
    </li>
  );
}

/** 移动端产品项：可折叠子列表（对齐抽屉侧边栏的嵌套分类结构） */
function GroupSectionMobile({group, hideCurrentVersion, search, hash}) {
  const {entries, savePreferredVersionName} =
    useGroupVersions(group, hideCurrentVersion);
  const {collapsed, toggleCollapsed} = useCollapsible({initialState: true});
  if (entries.length === 0) {
    return null;
  }
  return (
    <li
      className={clsx('menu__list-item', {
        'menu__list-item--collapsed': collapsed,
      })}>
      <NavbarNavLink
        role="button"
        className="menu__link menu__link--sublist menu__link--sublist-caret"
        href="#"
        label={group.label}
        onClick={(e) => {
          e.preventDefault();
          toggleCollapsed();
        }}
      />
      <Collapsible lazy as="ul" className="menu__list" collapsed={collapsed}>
        {entries.map(({version, doc}) => (
          <li className="menu__list-item" key={version.name}>
            <NavbarNavLink
              className="menu__link"
              activeClassName="menu__link--active"
              label={version.label}
              to={`${doc.path}${search}${hash}`}
              onClick={() => savePreferredVersionName(version.name)}
            />
          </li>
        ))}
      </Collapsible>
    </li>
  );
}

export default function ProductsVersionsNavbarItem({mobile = false, ...props}) {
  const Comp = mobile ? MobileLayout : DesktopLayout;
  return <Comp {...props} />;
}
