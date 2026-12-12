<template>
	<q-layout view="hHh Lpr fFf" class="app-shell">
		<!-- 侧边菜单：桌面端常驻，移动端抽屉 -->
		<q-drawer
			v-model="drawerModel"
			show-if-above
			:width="220"
			:breakpoint="992"
			:bordered="false"
			class="app-drawer"
		>
			<sidebar />
		</q-drawer>

		<!-- 顶部栏 -->
		<q-header elevated class="app-header-wrap">
			<app-header />
		</q-header>

		<!-- 主内容区 -->
		<q-page-container class="app-main">
			<router-view v-slot="{ Component, route }">
				<transition name="fade-transform" mode="out-in">
					<keep-alive :max="15">
						<component :is="Component" :key="route.path" />
					</keep-alive>
				</transition>
			</router-view>
		</q-page-container>
	</q-layout>
</template>

<script setup lang="ts">
import { computed, onMounted, watch } from 'vue';
import { useQuasar } from 'quasar';
import { useAppStore } from '@/store/modules/app';
import { initMessageBox, initPush } from '@/utils/push';
import AppHeader from './components/AppHeader.vue';
import Sidebar from './components/Sidebar.vue';

const $q = useQuasar();
const appStore = useAppStore();

/** 抽屉开关与 store 双向同步（移动端由 Quasar 自行管理遮罩） */
const drawerModel = computed({
	get: () => appStore.sidebar.opened,
	set: value => {
		if (value !== appStore.sidebar.opened) {
			appStore.toggleSideBar(false);
		}
	}
});

/**
 * 响应式：与 RuoYi 原实现一致，宽度 < 992 视为移动端并收起侧边栏。
 * 否则移动端首屏会被抽屉遮罩盖住内容。
 */
const WIDTH = 992;
watch(
	() => $q.screen.width,
	w => {
		if (w - 1 < WIDTH) {
			appStore.toggleDevice('mobile');
			if (appStore.sidebar.opened) {
				appStore.closeSideBar({ withoutAnimation: true });
			}
		} else {
			appStore.toggleDevice('desktop');
		}
	},
	{ immediate: true }
);

onMounted(async () => {
	// 未读消息与 SSE 推送
	try {
		await initMessageBox();
	} finally {
		initPush();
	}
});
</script>

<style scoped>
.app-drawer {
	background: #1f2d3d;
}

.app-header-wrap {
	background: transparent;
	color: inherit;
	box-shadow: none;
}

.app-main {
	background: var(--q-color-page, #f5f7fa);
}

/* 路由切换动画 */
.fade-transform-enter-active,
.fade-transform-leave-active {
	transition: all 0.2s;
}

.fade-transform-enter-from {
	opacity: 0;
	transform: translateX(-8px);
}

.fade-transform-leave-to {
	opacity: 0;
	transform: translateX(8px);
}
</style>
