<template>
	<q-page class="q-page--pad">
		<div class="row items-center q-gutter-md q-mb-md">
			<q-avatar size="52px" color="primary" text-color="white">
				<img v-if="userStore.avatar" :src="userStore.avatar" alt="avatar" />
				<q-icon v-else name="person" />
			</q-avatar>
			<div>
				<div class="text-h6">{{ greeting }}，{{ userStore.nickname || '访客' }}</div>
				<div class="text-caption text-grey-7">
					{{ userStore.roles.join(' / ') || '—' }} · 今天也很适合写代码
				</div>
			</div>
		</div>

		<div class="row q-col-gutter-md">
			<div v-for="stat in stats" :key="stat.label" class="col-12 col-sm-6 col-md-3">
				<q-card flat bordered class="q-pa-md stat-card">
					<q-icon :name="stat.icon" size="22px" :color="stat.color" />
					<div class="text-h5 q-mt-sm">{{ stat.value }}</div>
					<div class="text-caption text-grey-7">{{ stat.label }}</div>
				</q-card>
			</div>
		</div>

		<q-card flat bordered class="q-mt-md q-pa-md">
			<div class="text-subtitle1 text-weight-medium">当前前端栈</div>
			<div class="row q-gutter-sm q-mt-sm">
				<q-chip v-for="tech in stack" :key="tech" dense square color="grey-3" text-color="grey-9">
					{{ tech }}
				</q-chip>
			</div>
		</q-card>
	</q-page>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import { usePermissionStore } from '@/store/modules/permission';
import { useUserStore } from '@/store/modules/user';

const userStore = useUserStore();
const permissionStore = usePermissionStore();

const greeting = computed(() => {
	const hour = new Date().getHours();
	if (hour < 6) return '夜深了';
	if (hour < 12) return '早上好';
	if (hour < 14) return '中午好';
	if (hour < 18) return '下午好';
	return '晚上好';
});

const stats = computed(() => [
	{ label: '可访问菜单', value: permissionStore.sidebarRouters.length, icon: 'menu', color: 'primary' },
	{ label: '用户角色', value: userStore.roles.length, icon: 'badge', color: 'teal' },
	{ label: '权限点', value: userStore.permissions.length, icon: 'key', color: 'orange' },
	{ label: '已注册路由', value: permissionStore.routes.length, icon: 'account_tree', color: 'purple' }
]);

const stack = ['Quasar 2.36', 'Vue 3.5', 'vxe-table 4.20', 'Element Plus 2.14', 'Vite 8', 'Pinia 4'];
</script>

<style scoped>
.stat-card {
	border-radius: 12px;
}
</style>
