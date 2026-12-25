angular.module('school')
    .controller('Attend', ['$http', '$scope', '$filter', function ($http, $scope, $filter) {
        var at = this, vm = $scope.vm;
        at.date = new Date(); at.leave = {};
        at.statuses = [{ id: 0, name: 'Có mặt' }, { id: 1, name: 'Vắng' }, { id: 2, name: 'Nghỉ phép' }];
        at.leaveNames = ['Chờ duyệt', 'Đã duyệt', 'Từ chối'];

        function day(d) { return $filter('date')(d, 'yyyy-MM-dd'); }
        function fail(res) {
            at.msg = res.status === 409 ? 'Trùng đơn hoặc dữ liệu đã được xử lý' : 'Dữ liệu không hợp lệ hoặc không có quyền';
        }
        function loadLeaves() {
            $http.get('/api/leaves').then(function (r) { at.leaves = r.data; }, fail);
        }

        at.load = function () {
            at.rows = [];
            if (!at.classId || !at.date) return;
            $http.get('/api/attendance', { params: { classId: at.classId, date: day(at.date) } })
                .then(function (r) { at.rows = r.data; }, fail);
        };
        at.save = function () {
            $http.post('/api/attendance', { classId: at.classId, date: day(at.date), items: at.rows })
                .then(function () { at.msg = 'Đã lưu điểm danh'; at.load(); }, fail);
        };
        at.history = function () {
            $http.get('/api/attendance/student/' + at.childId)
                .then(function (r) { at.records = r.data; }, fail);
        };
        at.send = function () {
            var b = angular.copy(at.leave);
            b.fromDate = day(at.leave.fromDate); b.toDate = day(at.leave.toDate);
            $http.post('/api/leaves', b).then(function () {
                at.msg = 'Đã gửi đơn'; at.leave = {}; loadLeaves();
            }, fail);
        };
        at.approve = function (l) {
            $http.put('/api/leaves/' + l.id + '/approve').then(function () {
                at.msg = 'Đã duyệt'; loadLeaves(); at.load();
            }, fail);
        };
        at.reject = function (l) {
            var reason = prompt('Lý do từ chối');
            if (!reason) return;
            $http.put('/api/leaves/' + l.id + '/reject', { reason: reason }).then(function () {
                at.msg = 'Đã từ chối'; loadLeaves();
            }, fail);
        };

        $http.get('/api/students', { params: { size: 100 } })
            .then(function (r) { at.students = r.data.items; }, fail);
        if (vm.isStaff)
            $http.get('/api/classes', { params: { size: 100 } })
                .then(function (r) { at.classes = r.data.items; }, fail);
        loadLeaves();
    }]);