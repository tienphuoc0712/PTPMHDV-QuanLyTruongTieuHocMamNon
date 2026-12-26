angular.module('school')
    .controller('Health', ['$http', '$scope', function ($http, $scope) {
        var hc = this;
        hc.q = { page: 1, size: 10 };

        hc.load = function () {
            $http.get('/api/students', { params: hc.q }).then(function (r) {
                hc.items = r.data.items; hc.total = r.data.total;
            }, function () { hc.msg = 'Không tải được danh sách'; });
        };
        hc.edit = function (s) { hc.form = angular.copy(s); hc.msg = ''; };
        hc.save = function () {
            $http.put('/api/health-notes/' + hc.form.id, hc.form).then(function () {
                hc.msg = 'Đã lưu'; hc.form = null; hc.load(); $scope.vm.search();
            }, function (res) {
                hc.msg = res.status === 409 ? 'Hồ sơ vừa được người khác sửa, hãy bấm Tìm rồi sửa lại'
                    : 'Không lưu được';
            });
        };

        hc.load();
    }]);