<template>
	<div class="login-page">
		<div class="login-page__bg" />
		<div class="login-page__inner">
			<!-- 品牌区 -->
			<section class="login-brand">
				<div class="brand-pill">Workspace</div>
				<h1 class="brand-title">{{ appTitle }}</h1>
				<p class="brand-desc">
					企业级后台管理系统 · 动态菜单、细粒度权限、多主题布局。
					<br />
					前端 Quasar + vxe-table + Element Plus 混合栈。
				</p>
				<div class="brand-keys">
					<div v-for="item in highlights" :key="item" class="brand-key">{{ item }}</div>
				</div>
			</section>

			<!-- 登录卡 -->
			<q-card class="login-card" flat>
				<div class="login-card__title">登录</div>
				<div class="login-card__sub">使用当前账号体系登录到业务工作台</div>

				<q-form ref="loginFormRef" class="q-mt-lg" @submit.prevent="handleLogin">
					<q-input
						v-model="loginForm.username"
						label="用户名"
						placeholder="请输入用户名"
						outlined
						dense
						class="q-mb-md"
						:rules="[(val: string) => !!val || '请输入用户名']"
						lazy-rules
					>
						<template #prepend><q-icon name="person" /></template>
					</q-input>

					<q-input
						v-model="loginForm.password"
						label="密码"
						placeholder="请输入密码"
						:type="showPassword ? 'text' : 'password'"
						outlined
						dense
						class="q-mb-md"
						:rules="[(val: string) => !!val || '请输入密码']"
						lazy-rules
					>
						<template #prepend><q-icon name="lock" /></template>
						<template #append>
							<q-icon
								:name="showPassword ? 'visibility_off' : 'visibility'"
								class="cursor-pointer"
								@click="showPassword = !showPassword"
							/>
						</template>
					</q-input>

					<q-input
						v-if="captchaEnabled"
						v-model="loginForm.code"
						label="验证码"
						placeholder="请输入验证码"
						outlined
						dense
						class="q-mb-md"
						:rules="[(val: string) => !!val || '请输入验证码']"
						lazy-rules
					>
						<template #append>
							<img v-if="codeUrl" :src="codeUrl" class="captcha-img" alt="验证码" @click="getCode" />
						</template>
					</q-input>

					<div class="row items-center justify-between q-mb-md">
						<q-checkbox v-model="loginForm.rememberMe" label="记住我" dense />
					</div>

					<q-btn
						type="submit"
						color="primary"
						class="full-width"
						unelevated
						no-caps
						size="md"
						label="登 录"
						:loading="loading"
					/>
				</q-form>

				<div class="login-card__footer">Copyright © 2018-{{ currentYear }} All Rights Reserved.</div>
			</q-card>
		</div>
	</div>
</template>

<script setup lang="ts">
import { to } from 'await-to-js';
import { ref } from 'vue';
import { useRouter, useRoute } from 'vue-router';
import { Notify } from 'quasar';
import { getCodeImg } from '@/api/login';
import type { LoginData } from '@/api/types';
import { useUserStore } from '@/store/modules/user';

const appTitle = import.meta.env.VITE_APP_TITLE;
const currentYear = new Date().getFullYear();
const highlights = ['动态菜单', '细粒度权限', '多主题布局', '深浅色主题'];

const userStore = useUserStore();
const router = useRouter();
const route = useRoute();

const loginFormRef = ref();
const showPassword = ref(false);
const loading = ref(false);
const captchaEnabled = ref(false);
const codeUrl = ref('');
const redirect = ref('/');

const loginForm = ref<LoginData>({
	username: 'admin',
	password: 'admin123',
	rememberMe: false,
	code: '',
	uuid: ''
} as LoginData);

// 登录后回跳地址
redirect.value = route.query?.redirect ? decodeURIComponent(String(route.query.redirect)) : '/';

/** 获取验证码配置（后端关闭验证码时不渲染输入框） */
const getCode = async () => {
	const res = await getCodeImg();
	const { data } = res;
	captchaEnabled.value = data.captchaEnabled === undefined ? true : data.captchaEnabled;
	if (captchaEnabled.value) {
		loginForm.value.code = '';
		codeUrl.value = 'data:image/gif;base64,' + data.img;
		loginForm.value.uuid = data.uuid;
	}
};

const handleLogin = async () => {
	loading.value = true;
	try {
		if (loginForm.value.rememberMe) {
			localStorage.setItem('username', String(loginForm.value.username));
			localStorage.setItem('rememberMe', 'true');
		} else {
			localStorage.removeItem('username');
			localStorage.removeItem('rememberMe');
		}

		const [err] = await to(userStore.login(loginForm.value));
		if (err) {
			// 请求层已弹出错误提示，这里只补刷验证码
			if (captchaEnabled.value) {
				await getCode();
			}
			return;
		}

		Notify.create({ type: 'positive', message: '登录成功', timeout: 1500 });
		await router.push(redirect.value || '/');
	} finally {
		loading.value = false;
	}
};

onMounted(() => {
	getCode();
	const username = localStorage.getItem('username');
	const rememberMe = localStorage.getItem('rememberMe');
	if (username) {
		loginForm.value.username = username;
		loginForm.value.password = '';
		loginForm.value.rememberMe = rememberMe === 'true';
	}
});
</script>

<style scoped>
.login-page {
	position: relative;
	display: flex;
	align-items: center;
	justify-content: center;
	min-height: 100vh;
	padding: 24px;
	overflow: hidden;
	background: #f0f4f9;
}

.login-page__bg {
	position: absolute;
	inset: 0;
	background:
		radial-gradient(circle at 12% 18%, rgba(25, 118, 210, 0.16), transparent 46%),
		radial-gradient(circle at 88% 78%, rgba(0, 150, 136, 0.14), transparent 44%);
}

.login-page__inner {
	position: relative;
	display: flex;
	align-items: center;
	gap: 64px;
	width: 100%;
	max-width: 1040px;
	flex-wrap: wrap;
	justify-content: center;
}

.login-brand {
	flex: 1 1 320px;
	max-width: 460px;
}

.brand-pill {
	display: inline-block;
	padding: 3px 12px;
	border-radius: 999px;
	background: rgba(25, 118, 210, 0.1);
	color: var(--q-primary);
	font-size: 12px;
	font-weight: 600;
	letter-spacing: 0.4px;
}

.brand-title {
	margin: 16px 0 0;
	font-size: 30px;
	line-height: 1.3;
	font-weight: 700;
	color: #1a2332;
}

.brand-desc {
	margin: 14px 0 0;
	color: #5b6b7c;
	font-size: 14px;
	line-height: 1.9;
}

.brand-keys {
	display: flex;
	flex-wrap: wrap;
	gap: 8px;
	margin-top: 22px;
}

.brand-key {
	padding: 6px 14px;
	border-radius: 8px;
	background: #fff;
	color: #3d4d5c;
	font-size: 13px;
	box-shadow: 0 1px 3px rgba(0, 0, 0, 0.06);
}

.login-card {
	width: 380px;
	max-width: 100%;
	padding: 32px 28px 20px;
	border-radius: 16px;
	box-shadow: 0 12px 40px rgba(15, 35, 60, 0.12);
}

.login-card__title {
	font-size: 22px;
	font-weight: 600;
	color: #1a2332;
}

.login-card__sub {
	margin-top: 6px;
	font-size: 13px;
	color: #7a8896;
}

.login-card__footer {
	margin-top: 24px;
	text-align: center;
	font-size: 12px;
	color: #9aa7b4;
}

.captcha-img {
	height: 32px;
	cursor: pointer;
	border-radius: 4px;
}

@media (max-width: 900px) {
	.login-brand {
		display: none;
	}
}
</style>
