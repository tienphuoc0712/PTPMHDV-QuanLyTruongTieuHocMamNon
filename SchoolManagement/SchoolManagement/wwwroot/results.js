angular.module('school')
    .controller('Results', ['$http', function ($http) {
        var rs = this;
        rs.filter = { schoolYear: '2026-2027', term: 'HK1' };
        rs.form = {};

        function fail() { rs.msg = 'Không thực hiện được, hãy kiểm tra dữ liệu (cần điểm hoặc nhận xét)'; }

        rs.loadStudents = function () {
            rs.studentId = null; rs.items = [];
            $http.get('/api/students', { params: { classId: rs.classId, size: 100 } })
                .then(function (r) { rs.students = r.data.items; }, fail);
        };
        rs.load = function () {
            rs.items = []; rs.average = null;
            if (!rs.studentId) return;
            var p = angular.extend({ studentId: rs.studentId }, rs.filter);
            $http.get('/api/results', { params: p }).then(function (r) {
                rs.items = r.data.items; rs.average = r.data.average;
            }, fail);
        };
        rs.save = function () {
            var body = angular.extend({ studentId: rs.studentId }, rs.filter, rs.form);
            $http.post('/api/results', body).then(function () {
                rs.msg = 'Đã lưu'; rs.form = {}; rs.load();
            }, fail);
        };
        rs.edit = function (x) { rs.form = { subject: x.subject, score: x.score, comment: x.comment }; };
        rs.remove = function (x) {
            if (!confirm('Xóa kết quả môn ' + x.subject + '?')) return;
            $http.delete('/api/results/' + x.id).then(rs.load, fail);
        };

        rs.loadStudents();
    }]);