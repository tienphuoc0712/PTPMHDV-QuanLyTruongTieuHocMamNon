angular.module('school')
    .controller('Notices', ['$http', function ($http) {
        var nc = this;
        nc.form = { classId: null, sms: false };

        function fail() { nc.msg = 'Không thực hiện được (giáo viên phải chọn lớp của mình)'; }
        function load() {
            $http.get('/api/notifications').then(function (r) { nc.items = r.data; }, fail);
        }
        nc.read = function (n) {
            $http.put('/api/notifications/' + n.id + '/read').then(load, fail);
        };
        nc.send = function () {
            $http.post('/api/notifications/event', nc.form).then(function (r) {
                nc.msg = 'Đã gửi đến ' + r.data.count + ' phụ huynh';
                nc.form = { classId: null, sms: false };
            }, fail);
        };
        load();
    }]);