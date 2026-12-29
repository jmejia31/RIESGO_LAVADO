import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { SidebarMenuNode } from './sidebar-menu.models';

@Component({
  selector: 'app-sidebar-menu-node',
  standalone: true,
  imports: [CommonModule, RouterLink, SidebarMenuNodeComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let item = node();
    @let hasChildren = (item.children?.length ?? 0) > 0;
    @let expanded = isExpanded();
    @let active = isActive();
    @let ancestorActive = isAncestorActive();

    <div class="sidebar-tree-item" [attr.data-menu-level]="level()" [attr.data-menu-id]="item.id">
      @if (hasChildren) {
        <button
          type="button"
          data-ui-control="navigation"
          [attr.data-menu-group]="item.id"
          [attr.aria-expanded]="expanded"
          [attr.aria-controls]="'submenu-' + item.id"
          [attr.title]="!sidebarOpen() ? item.label : null"
          (click)="onGroupClick()"
          (keydown)="onGroupKeydown($event)"
          class="institutional-selection__item sidebar-tree-trigger flex items-center justify-between gap-2 rounded-xl transition-all duration-200 group relative"
          [class.is-ancestor-active]="ancestorActive"
          [class.sidebar-tree-trigger--root]="level() === 0"
          [class.px-3]="!sidebarOpen() && level() === 0"
          [class.px-2.5]="sidebarOpen()"
          [class.py-2]="level() === 0"
          [class.py-1.5]="level() > 0"
          [style.padding-left.rem]="sidebarOpen() ? (0.65 + level() * 0.55) : null">
          <span class="flex items-center gap-2.5 min-w-0">
            <svg aria-hidden="true" focusable="false"
              class="flex-shrink-0 transition-transform duration-200 group-hover:scale-105"
              [class.w-5]="level() === 0"
              [class.h-5]="level() === 0"
              [class.w-4]="level() > 0"
              [class.h-4]="level() > 0"
              fill="none" viewBox="0 0 24 24" stroke="currentColor">
              @switch (item.icon) {
                @case ('users') {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 4.354a4 4 0 110 5.292M15 21H3v-1a6 6 0 0112 0v1zm0 0h6v-1a6 6 0 00-9-5.197M13 7a4 4 0 11-8 0 4 4 0 018 0z"/>
                }
                @case ('chart-bar') {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 19v-6a2 2 0 00-2-2H5a2 2 0 00-2 2v6a2 2 0 002 2h2a2 2 0 002-2zm0 0V9a2 2 0 012-2h2a2 2 0 012 2v10m-6 0a2 2 0 002 2h2a2 2 0 002-2m0 0V5a2 2 0 012-2h2a2 2 0 012 2v14a2 2 0 01-2 2h-2a2 2 0 01-2-2z"/>
                }
                @case ('shield') {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12l2 2 4-4m5.618-4.016A11.955 11.955 0 0112 2.944a11.955 11.955 0 01-8.618 3.04A12.02 12.02 0 003 9c0 5.591 3.824 10.29 9 11.622 5.176-1.332 9-6.03 9-11.622 0-1.042-.133-2.052-.382-3.016z"/>
                }
                @case ('document') {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z"/>
                }
                @case ('cog') {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M10.325 4.317c.426-1.756 2.924-1.756 3.35 0a1.724 1.724 0 002.573 1.066c1.543-.94 3.31.826 2.37 2.37a1.724 1.724 0 001.065 2.572c1.756.426 1.756 2.924 0 3.35a1.724 1.724 0 00-1.066 2.573c.94 1.543-.826 3.31-2.37 2.37a1.724 1.724 0 00-2.572 1.065c-.426 1.756-2.924 1.756-3.35 0a1.724 1.724 0 00-2.573-1.066c-1.543.94-3.31-.826-2.37-2.37a1.724 1.724 0 00-1.065-2.572c-1.756-.426-1.756-2.924 0-3.35a1.724 1.724 0 001.066-2.573c-.94-1.543.826-3.31 2.37-2.37.996.608 2.296.07 2.572-1.065z"/>
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 12a3 3 0 11-6 0 3 3 0 016 0z"/>
                }
                @case ('upload') {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 16v1a3 3 0 003 3h10a3 3 0 003-3v-1m-4-8l-4-4m0 0L8 8m4-4v12"/>
                }
                @case ('layers') {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 2L2 7l10 5 10-5-10-5zM2 17l10 5 10-5M2 12l10 5 10-5"/>
                }
                @case ('folder') {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M3 7a2 2 0 012-2h5l2 2h7a2 2 0 012 2v8a2 2 0 01-2 2H5a2 2 0 01-2-2V7z"/>
                }
                @default {
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 6h16M4 12h16M4 18h16"/>
                }
              }
            </svg>
            @if (sidebarOpen()) {
              <span class="truncate"
                [class.text-[11px]]="level() === 0"
                [class.font-bold]="level() === 0"
                [class.uppercase]="level() === 0"
                [class.tracking-wider]="level() === 0"
                [class.text-[13px]]="level() > 0"
                [class.font-semibold]="level() > 0">
                {{ item.label }}
              </span>
            } @else {
              <span class="sr-only">{{ item.label }}</span>
            }
          </span>
          @if (sidebarOpen()) {
            <svg aria-hidden="true" focusable="false"
              class="w-4 h-4 flex-shrink-0 transition-transform duration-200 opacity-80"
              [class.rotate-90]="expanded"
              fill="none" viewBox="0 0 24 24" stroke="currentColor">
              <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 5l7 7-7 7"/>
            </svg>
          }
        </button>

        @if (sidebarOpen()) {
          <div
            [id]="'submenu-' + item.id"
            role="group"
            [attr.aria-label]="item.label"
            class="sidebar-submenu-panel"
            [class.is-open]="expanded"
            [attr.aria-hidden]="!expanded">
            <div class="sidebar-submenu-inner">
              <div class="sidebar-submenu-list space-y-0.5 py-1"
                [class.sidebar-submenu-list--nested]="level() >= 1">
                @for (child of item.children; track child.id) {
                  <app-sidebar-menu-node
                    [node]="child"
                    [level]="level() + 1"
                    [sidebarOpen]="sidebarOpen()"
                    [expandedIds]="expandedIds()"
                    [activeNodeId]="activeNodeId()"
                    [activeAncestorIds]="activeAncestorIds()"
                    (toggleGroup)="toggleGroup.emit($event)"
                    (navigate)="navigate.emit($event)" />
                }
              </div>
            </div>
          </div>
        }
      } @else if (item.route) {
        <a
          [routerLink]="item.route"
          [queryParams]="item.queryParams"
          [attr.data-menu-link]="item.id"
          [attr.aria-current]="active ? 'page' : null"
          [attr.title]="!sidebarOpen() ? item.label : null"
          (click)="navigate.emit(item)"
          class="institutional-selection__item sidebar-tree-leaf flex items-center gap-2.5 px-2.5 rounded-xl transition-all duration-200 group relative"
          [class.is-selected]="active"
          [class.py-2]="level() <= 1"
          [class.py-1.5]="level() >= 2"
          [style.padding-left.rem]="sidebarOpen() ? (0.65 + level() * 0.55) : null">
          <svg aria-hidden="true" focusable="false"
            class="flex-shrink-0 transition-transform duration-200 group-hover:scale-110"
            [class.w-4]="level() >= 1"
            [class.h-4]="level() >= 1"
            [class.w-5]="level() === 0"
            [class.h-5]="level() === 0"
            fill="none" viewBox="0 0 24 24" stroke="currentColor">
            @switch (item.icon) {
              @case ('users') {
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 4.354a4 4 0 110 5.292M15 21H3v-1a6 6 0 0112 0v1zm0 0h6v-1a6 6 0 00-9-5.197M13 7a4 4 0 11-8 0 4 4 0 018 0z"/>
              }
              @case ('chart-bar') {
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 19v-6a2 2 0 00-2-2H5a2 2 0 00-2 2v6a2 2 0 002 2h2a2 2 0 002-2zm0 0V9a2 2 0 012-2h2a2 2 0 012 2v10m-6 0a2 2 0 002 2h2a2 2 0 002-2m0 0V5a2 2 0 012-2h2a2 2 0 012 2v14a2 2 0 01-2 2h-2a2 2 0 01-2-2z"/>
              }
              @case ('shield') {
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12l2 2 4-4m5.618-4.016A11.955 11.955 0 0112 2.944a11.955 11.955 0 01-8.618 3.04A12.02 12.02 0 003 9c0 5.591 3.824 10.29 9 11.622 5.176-1.332 9-6.03 9-11.622 0-1.042-.133-2.052-.382-3.016z"/>
              }
              @case ('document') {
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z"/>
              }
              @case ('cog') {
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M10.325 4.317c.426-1.756 2.924-1.756 3.35 0a1.724 1.724 0 002.573 1.066c1.543-.94 3.31.826 2.37 2.37a1.724 1.724 0 001.065 2.572c1.756.426 1.756 2.924 0 3.35a1.724 1.724 0 00-1.066 2.573c.94 1.543-.826 3.31-2.37 2.37a1.724 1.724 0 00-2.572 1.065c-.426 1.756-2.924 1.756-3.35 0a1.724 1.724 0 00-2.573-1.066c-1.543.94-3.31-.826-2.37-2.37a1.724 1.724 0 00-1.065-2.572c-1.756-.426-1.756-2.924 0-3.35a1.724 1.724 0 001.066-2.573c-.94-1.543.826-3.31 2.37-2.37.996.608 2.296.07 2.572-1.065z"/>
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 12a3 3 0 11-6 0 3 3 0 016 0z"/>
              }
              @case ('upload') {
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 16v1a3 3 0 003 3h10a3 3 0 003-3v-1m-4-8l-4-4m0 0L8 8m4-4v12"/>
              }
              @case ('layers') {
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 2L2 7l10 5 10-5-10-5zM2 17l10 5 10-5M2 12l10 5 10-5"/>
              }
              @default {
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 6h16M4 12h16M4 18h16"/>
              }
            }
          </svg>
          @if (sidebarOpen()) {
            <span class="truncate"
              [class.text-[13px]]="level() <= 2"
              [class.text-xs]="level() >= 3"
              [class.font-medium]="!active"
              [class.font-semibold]="active">
              {{ item.label }}
            </span>
          } @else {
            <span class="sr-only">{{ item.label }}</span>
          }
        </a>
      }
    </div>
  `
})
export class SidebarMenuNodeComponent {
  readonly node = input.required<SidebarMenuNode>();
  readonly level = input<number>(0);
  readonly sidebarOpen = input<boolean>(true);
  readonly expandedIds = input.required<ReadonlySet<string>>();
  readonly activeNodeId = input<string | null>(null);
  readonly activeAncestorIds = input.required<ReadonlySet<string>>();

  readonly toggleGroup = output<string>();
  readonly navigate = output<SidebarMenuNode>();

  readonly isExpanded = computed(() => this.expandedIds().has(this.node().id));
  readonly isActive = computed(() => this.activeNodeId() === this.node().id);
  readonly isAncestorActive = computed(() => this.activeAncestorIds().has(this.node().id));

  onGroupClick(): void {
    this.toggleGroup.emit(this.node().id);
  }

  onGroupKeydown(event: KeyboardEvent): void {
    if (event.key === 'ArrowRight' && !this.isExpanded()) {
      event.preventDefault();
      this.toggleGroup.emit(this.node().id);
    } else if (event.key === 'ArrowLeft' && this.isExpanded()) {
      event.preventDefault();
      this.toggleGroup.emit(this.node().id);
    }
  }
}
