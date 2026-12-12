<template>
	<header class="app-header">
		<!-- 左：折叠按钮 + 面包屑 -->
		<div class="app-header__left">
			<q-btn flat dense round :icon="sidebarOpened ? 'menu_open' : 'menu'" @click="toggleSidebar">
				<q-tooltip>{{ sidebarOpened ? '收起菜单' : '展开菜单' }}</q-tooltip>
			</q-btn>

			<q-breadcrumbs class="app-breadcrumb" active-color="primary">
				<q-breadcrumbs-el label="首页" icon="home" to="/index" />
				<q-breadcrumbs-el
					v-for="(crumb, index) in breadcrumbs"
					:key="index"
					:label="crumb.title"
					:to="crumb.path"
				/>
			</q-breadcrumbs>
		</div>

		<!-- 右：全屏 + 用户菜单 -->
		<div class="app-header__right">
			<q-btn flat dense round icon="fullscreen" @click="toggleFullscreen">
				<q-tooltip>全屏</q-tooltip>
			</q-btn>

			<q-btn flat dense round icon="notifications_none">
				<q-badge v-if="unreadCount > 0" color="negative" floating>{{ unreadCount }}</q-badge>
				<q-tooltip>消息</q-tooltip>
			</q-btn>

			<q-separator vertical inset class="q-mx-sm" />

			<q-btn flat dense no-caps class="user-btn">
				<q-avatar size="28px" class="q-mr-sm">
					<img :src="userStore.avatar || defaultAvatar" alt="avatar" />
				</q-avatar>
				<span class="user-name">{{ userStore.nickname || '未登录' }}</span>
				<q-icon name="arrow_drop_down" />

				<q-menu anchor="bottom right" self="top right" :offset="[0, 8]">
					<q-list style="min-width: 160px">
						<q-item clickable v-close-popup to="/user/profile">
							<q-item-section avatar><q-icon name="person" /></q-item-section>
							<q-item-section>个人中心</q-item-section>
						</q-item>
						<q-separator />
						<q-item clickable v-close-popup @click="handleLogout">
							<q-item-section avatar><q-icon name="logout" color="negative" /></q-item-section>
							<q-item-section class="text-negative">退出登录</q-item-section>
						</q-item>
					</q-list>
				</q-menu>
			</q-btn>
		</div>
	</header>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { useQuasar } from 'quasar';
import defaultAvatar from '@/assets/images/profile.jpg';
import { useAppStore } from '@/store/modules/app';
import { useNoticeStore } from '@/store/modules/notice';
import { useUserStore } from '@/store/modules/user';
import modal from '@/plugins/modal';

const route = useRoute();
const router = useRouter();
const $q = useQuasar();
const appStore = useAppStore();
const userStore = useUserStore();
const noticeStore = useNoticeStore();

const sidebarOpened = computed(() => appStore.sidebar.opened);
const unreadCount = computed(() => noticeStore.unreadCount);

const toggleSidebar = () => {
	appStore.toggleSideBar(false);
};

/** 面包屑：从 matched 里取带 title 的层级 */
const breadcrumbs = computed(() => {
	return route.matched
		.filter(item => item.meta?.title && item.path !== '/index')
		.map(item => ({
			title: item.meta.title as string,
			path: item.path
		}));
});

const isFullscreen = ref(false);
const toggleFullscreen = () => {
	if (!document.fullscreenElement) {
		document.documentElement.requestFullscreen();
		isFullscreen.value = true;
	} else {
		document.exitFullscreen();
		isFullscreen.value = false;
	}
};

const handleLogout = async () => {
	try {
		await modal.confirm('确定要退出登录吗？');
	} catch {
		return;
	}
	await userStore.logout();
	router.push('/login');
};
</script>

<style scoped>
.app-header {
	display: flex;
	align-items: center;
	justify-content: space-between;
	height: 56px;
	padding: 0 12px;
	background: #fff;
	border-bottom: 1px solid rgba(0, 0, 0, 0.06);
}

.app-header__left {
	display: flex;
	align-items: center;
	gap: 8px;
	min-width: 0;
}

.app-breadcrumb {
	font-size: 13px;
}

.app-header__right {
	display: flex;
	align-items: center;
	gap: 2px;
}

.user-btn {
	padding: 0 8px;
}

.user-name {
	max-width: 120px;
	overflow: hidden;
	text-overflow: ellipsis;
	white-space: nowrap;
	font-size: 13px;
}

:global(.body--dark) .app-header {
	background: #1d1d1d;
	border-bottom-color: rgba(255, 255, 255, 0.08);
}
</style>
