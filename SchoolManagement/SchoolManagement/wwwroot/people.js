angular.module('school')
    .controller('People', ['$http', '$scope', function ($http, $scope) {
        var pp = this;

        function fail(res) {
            pp.msg = res.status === 409 ? 'Không thực hiện được: còn lớp/học sinh liên quan, hoặc tài khoản đã được gắn'
                : 'Dữ liệu không hợp lệ hoặc có lỗi';
        }

        pp.load = function () {
            var url = pp.type === 'teachers' ? '/api/teachers' : '/api/parents/search';
            $http.get(url, { params: { search: pp.search, page: pp.page } }).then(function (r) {
                pp.items = r.data.items; pp.total = r.data.total;
            }, fail);
        };

        pp.open = function (type) {
            pp.type = type; pp.page = 1; pp.search = ''; pp.form = {}; pp.msg = ''; pp.items = [];
            var role = type === 'teachers' ? 'Teacher' : 'Parent';
            $http.get('/api/accounts', { params: { role: role } })
                .then(function (r) { pp.accounts = r.data; }, fail);
            pp.load();
        };

        function done() {
            pp.msg = 'Đã lưu'; pp.form = {}; pp.load();
            $http.get('/api/parents').then(function (r) { $scope.vm.parents = r.data; });
        }

        pp.edit = function (x) { pp.form = angular.copy(x); };

        pp.save = function () {
            var b = angular.copy(pp.form);
            b.email = b.email || null;
            var req = b.id ? $http.put('/api/' + pp.type + '/' + b.id, b)
                : $http.post('/api/' + pp.type, b);
            req.then(done, fail);
        };

        pp.remove = function (x) {
            if (!confirm('Xóa ' + x.fullName + '?')) return;
            $http.delete('/api/' + pp.type + '/' + x.id).then(done, fail);
        };

        pp.open('teachers');
    }])
    .controller('TeacherPick', ['$http', function ($http) {
        var tp = this;
        $http.get('/api/teachers', { params: { size: 100 } })
            .then(function (r) { tp.list = r.data.items; });
    }]);