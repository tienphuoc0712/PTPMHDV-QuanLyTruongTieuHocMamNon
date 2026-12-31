angular.module('school', [])
    .config(['$httpProvider', function ($httpProvider) {
        $httpProvider.interceptors.push(['$q', '$rootScope', function ($q, $rootScope) {
            return {
                request: function (config) {
                    var token = sessionStorage.getItem('token');
                    if (token) config.headers.Authorization = 'Bearer ' + token;
                    return config;
                },
                responseError: function (res) {
                    if (res.status === 401) $rootScope.$broadcast('logout');
                    return $q.reject(res);
                }
            };
        }]);
    }])
    .controller('Main', ['$http', '$scope', '$filter', function ($http, $scope, $filter) {
        var vm = this;
        vm.q = { search: '', sort: 'name', desc: false, page: 1, size: 10 };
        vm.student = {}; vm.parent = {}; vm.room = {}; vm.auth = {};

        function fail(res) {
            var texts = {
                400: 'Dữ liệu không hợp lệ', 401: 'Phiên đăng nhập hết hạn',
                403: 'Không có quyền', 404: 'Không tìm thấy',
                409: 'Xung đột: trùng tên, lớp còn học sinh hoặc dữ liệu đã được sửa'
            };
            vm.msg = texts[res.status] || 'Có lỗi xảy ra';
        }

        function loadStudents() {
            return $http.get('/api/students', { params: vm.q }).then(function (r) {
                vm.students = r.data.items; vm.total = r.data.total;
            }, fail);
        }
        function loadClasses() {
            if (!vm.isStaff) return;
            $http.get('/api/classes', { params: { size: 100 } })
                .then(function (r) { vm.classes = r.data.items; }, fail);
        }
        function loadParents() {
            if (!vm.isAdmin) return;
            $http.get('/api/parents').then(function (r) { vm.parents = r.data; }, fail);
        }
        function reload() { loadStudents(); loadClasses(); loadParents(); }

        function start() {
            $http.get('/api/auth/me').then(function (r) {
                vm.user = r.data;
                vm.isAdmin = r.data.roles.indexOf('Admin') >= 0;
                vm.isStaff = vm.isAdmin || r.data.roles.indexOf('Teacher') >= 0;
                vm.tab = vm.isStaff ? 'reports' : 'students';
                reload();
            }, fail);
        }

        vm.login = function () {
            vm.msg = '';
            $http.post('/api/auth/login', vm.auth).then(function (r) {
                sessionStorage.setItem('token', r.data.token);
                vm.auth = {};
                start();
            }, function () { vm.msg = 'Sai email hoặc mật khẩu'; });
        };

        vm.logout = function () {
            sessionStorage.removeItem('token');
            vm.user = null; vm.students = []; vm.classes = []; vm.parents = [];
            vm.q.search = ''; vm.q.classId = null; vm.q.page = 1;
        };
        $scope.$on('logout', vm.logout);

        vm.search = function () { vm.msg = ''; vm.q.page = 1; loadStudents(); };
        vm.go = function (step) { vm.q.page += step; loadStudents(); };

        vm.editStudent = function (s) {
            vm.student = angular.copy(s);
            vm.student.dateOfBirth = new Date(s.dateOfBirth + 'T00:00:00');
        };

        vm.saveStudent = function () {
            var body = angular.copy(vm.student);
            body.dateOfBirth = $filter('date')(vm.student.dateOfBirth, 'yyyy-MM-dd');
            body.version = body.version || 1;
            var req = body.id ? $http.put('/api/students/' + body.id, body)
                : $http.post('/api/students', body);
            req.then(function () { vm.msg = 'Đã lưu'; vm.student = {}; reload(); }, fail);
        };

        vm.deleteStudent = function (s) {
            if (!confirm('Xóa học sinh ' + s.fullName + '?')) return;
            $http.delete('/api/students/' + s.id)
                .then(function () { vm.msg = 'Đã xóa'; reload(); }, fail);
        };

        vm.addParent = function () {
            $http.post('/api/parents', vm.parent).then(function () {
                vm.msg = 'Đã thêm phụ huynh'; vm.parent = {}; loadParents();
            }, fail);
        };

        vm.editClass = function (c) { vm.room = angular.copy(c); };

        vm.saveClass = function () {
            var body = { name: vm.room.name, teacherId: vm.room.teacherId || null };
            var req = vm.room.id ? $http.put('/api/classes/' + vm.room.id, body)
                : $http.post('/api/classes', body);
            req.then(function () { vm.msg = 'Đã lưu'; vm.room = {}; reload(); }, fail);
        };

        vm.deleteClass = function (c) {
            if (!confirm('Xóa lớp ' + c.name + '?')) return;
            $http.delete('/api/classes/' + c.id)
                .then(function () { vm.msg = 'Đã xóa'; reload(); }, fail);
        };

        if (sessionStorage.getItem('token')) start();
    }]);