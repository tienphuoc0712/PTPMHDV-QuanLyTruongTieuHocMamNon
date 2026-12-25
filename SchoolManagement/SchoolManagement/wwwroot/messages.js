angular.module('school')
    .controller('Chat', ['$http', function ($http) {
        var ct = this;

        function fail() { ct.msg = 'Không gửi hoặc tải được tin nhắn'; }

        ct.loadContacts = function () {
            $http.get('/api/messages/contacts').then(function (r) { ct.contacts = r.data; }, fail);
        };
        ct.open = function (c) {
            ct.current = c; ct.msg = '';
            $http.get('/api/messages/' + c.id).then(function (r) {
                ct.items = r.data; c.unread = 0;
            }, fail);
        };
        ct.send = function () {
            $http.post('/api/messages', { receiverId: ct.current.id, content: ct.text }).then(function () {
                ct.text = ''; ct.open(ct.current);
            }, fail);
        };

        ct.loadContacts();
    }]);