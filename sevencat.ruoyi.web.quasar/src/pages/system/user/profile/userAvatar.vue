<template>
	<div class="user-avatar" @click="editCropper">
		<img :src="options.img" title="点击上传头像" class="user-avatar__img" alt="avatar" />

		<el-dialog v-model="open" :title="title" width="800px" append-to-body @opened="modalOpened" @close="closeDialog">
			<div class="cropper-row">
				<div class="cropper-pane">
					<vue-cropper
						v-if="visible"
						ref="cropper"
						:img="options.img"
						:info="true"
						:auto-crop="options.autoCrop"
						:auto-crop-width="options.autoCropWidth"
						:auto-crop-height="options.autoCropHeight"
						:fixed-box="options.fixedBox"
						:output-type="options.outputType"
						@real-time="realTime"
					/>
				</div>
				<div class="preview-pane">
					<div class="avatar-preview">
						<img :src="options.previews.url" :style="options.previews.img" alt="preview" />
					</div>
				</div>
			</div>

			<div class="cropper-actions">
				<q-btn outline no-caps icon="upload" label="选择" @click="pickFile" />
				<input ref="fileInput" type="file" accept="image/*" class="hidden-input" @change="onFileChange" />

				<q-btn outline dense icon="add" @click="changeScale(1)">
					<q-tooltip>放大</q-tooltip>
				</q-btn>
				<q-btn outline dense icon="remove" @click="changeScale(-1)">
					<q-tooltip>缩小</q-tooltip>
				</q-btn>
				<q-btn outline dense icon="rotate_left" @click="rotateLeft">
					<q-tooltip>向左旋转</q-tooltip>
				</q-btn>
				<q-btn outline dense icon="rotate_right" @click="rotateRight">
					<q-tooltip>向右旋转</q-tooltip>
				</q-btn>

				<q-space />
				<q-btn color="primary" unelevated no-caps label="提 交" @click="uploadImg" />
			</div>
		</el-dialog>
	</div>
</template>

<script setup lang="ts">
import 'vue-cropper/dist/index.css';
import { reactive, ref, watch } from 'vue';
import { VueCropper } from 'vue-cropper';
import { uploadOss } from '@/api/system/oss';
import { updateUserProfile } from '@/api/system/user';
import modal from '@/plugins/modal';
import { useUserStore } from '@/store/modules/user';

defineOptions({ name: 'UserAvatar' });

interface Options {
	img: string | any;
	autoCrop: boolean;
	autoCropWidth: number;
	autoCropHeight: number;
	fixedBox: boolean;
	fileName: string;
	previews: any;
	outputType: string;
}

const userStore = useUserStore();

const open = ref(false);
const visible = ref(false);
const title = ref('修改头像');
const fileInput = ref<HTMLInputElement>();
const cropper = ref<any>({});

const options = reactive<Options>({
	img: userStore.avatar,
	autoCrop: true,
	autoCropWidth: 200,
	autoCropHeight: 200,
	fixedBox: true,
	outputType: 'png',
	fileName: '',
	previews: {}
});

// 头像以 store 为准，store 变更时同步裁剪组件内的图片地址
watch(
	() => userStore.avatar,
	val => {
		options.img = val;
	}
);

const editCropper = () => {
	open.value = true;
};

const modalOpened = () => {
	visible.value = true;
};

const rotateLeft = () => cropper.value.rotateLeft();
const rotateRight = () => cropper.value.rotateRight();
const changeScale = (num: number) => cropper.value.changeScale(num || 1);

/** 触发原生文件选择（替代 el-upload 的 before-upload） */
const pickFile = () => fileInput.value?.click();

const onFileChange = (event: Event) => {
	const input = event.target as HTMLInputElement;
	const file = input.files?.[0];
	if (!file) return;
	if (file.type.indexOf('image/') === -1) {
		modal.msgError('文件格式错误，请上传图片类型,如：JPG，PNG后缀的文件。');
		return;
	}
	const reader = new FileReader();
	reader.readAsDataURL(file);
	reader.onload = () => {
		options.img = reader.result;
		options.fileName = file.name;
	};
	// 允许重复选择同一文件
	input.value = '';
};

/** 提交裁剪结果 */
const uploadImg = async () => {
	cropper.value.getCropBlob(async (data: any) => {
		const formData = new FormData();
		formData.append('file', data, options.fileName || 'avatar.png');
		const res = await uploadOss(formData);
		await updateUserProfile({ avatar: res.data.ossId });
		// 先同步 pinia 再关弹窗：closeDialog 会用 store 的 avatar 回写 options.img
		options.img = res.data.url;
		userStore.setAvatar(res.data.url);
		visible.value = false;
		open.value = false;
		modal.msgSuccess('修改成功');
	});
};

const realTime = (data: any) => {
	options.previews = data;
};

const closeDialog = () => {
	options.img = userStore.avatar;
	visible.value = false;
};
</script>

<style scoped>
.user-avatar {
	position: relative;
	display: inline-block;
	width: 120px;
	height: 120px;
	cursor: pointer;
}

.user-avatar__img {
	width: 120px;
	height: 120px;
	object-fit: cover;
	border-radius: 50%;
	border: 4px solid rgba(0, 0, 0, 0.07);
	box-shadow: 0 2px 8px rgba(15, 35, 60, 0.1);
}

.user-avatar:hover::after {
	content: '+';
	position: absolute;
	inset: 0;
	display: flex;
	align-items: center;
	justify-content: center;
	color: #eee;
	background: rgba(0, 0, 0, 0.5);
	font-size: 24px;
	border-radius: 50%;
}

.cropper-row {
	display: flex;
	gap: 16px;
	flex-wrap: wrap;
}

.cropper-pane,
.preview-pane {
	flex: 1 1 320px;
	height: 350px;
	position: relative;
}

.preview-pane {
	display: flex;
	align-items: center;
	justify-content: center;
}

.avatar-preview {
	width: 200px;
	height: 200px;
	border-radius: 50%;
	overflow: hidden;
	box-shadow: 0 4px 16px rgba(15, 35, 60, 0.15);
}

.cropper-actions {
	display: flex;
	align-items: center;
	gap: 8px;
	margin-top: 14px;
	flex-wrap: wrap;
}

.hidden-input {
	display: none;
}
</style>
