<template>
	<q-card v-show="show" flat bordered class="crud-search">
		<div class="crud-search__head" @click="toggle">
			<div class="crud-search__heading">
				<span class="crud-search__kicker">Search Filters</span>
				<span class="crud-search__title">{{ title }}</span>
			</div>
			<q-icon :name="show ? 'expand_less' : 'expand_more'" size="20px" class="crud-search__caret" />
		</div>

		<el-form ref="formRef" :model="model" :inline="true" class="crud-search__form">
			<slot />
		</el-form>
	</q-card>
</template>

<script setup lang="ts">
import { computed } from 'vue';

defineOptions({ name: 'SearchPanel' });

/**
 * 查询条件面板
 *
 * 统一各列表页的“筛选条件”卡片外观与折叠交互，内部仍使用 Element Plus 的 el-form，
 * 这样 rules / resetFields / 校验行为与原项目完全一致。
 */
const props = withDefaults(
	defineProps<{
		model: Record<string, any>;
		title?: string;
		collapsible?: boolean;
	}>(),
	{
		title: '筛选条件',
		collapsible: true
	}
);

const show = defineModel<boolean>('show', { default: true });
const formRef = defineModel<ElFormInstance | undefined>('formRef', { default: undefined });

const toggle = () => {
	if (props.collapsible) {
		show.value = !show.value;
	}
};

defineExpose({ formRef });
</script>

<style scoped>
.crud-search {
	border-radius: 12px;
	background: #fff;
	padding: 8px 16px 4px;
	flex-shrink: 0;
}

.crud-search__head {
	display: flex;
	align-items: center;
	justify-content: space-between;
	padding: 6px 0 10px;
	cursor: pointer;
	user-select: none;
}

.crud-search__heading {
	display: flex;
	flex-direction: column;
	gap: 2px;
}

.crud-search__kicker {
	font-size: 10px;
	letter-spacing: 0.9px;
	text-transform: uppercase;
	color: #9aa7b4;
}

.crud-search__title {
	font-size: 14px;
	font-weight: 600;
	color: #1a2332;
}

.crud-search__caret {
	color: #9aa7b4;
}

.crud-search__form {
	display: flex;
	flex-wrap: wrap;
	gap: 0 8px;
}
</style>
